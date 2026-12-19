using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Engine.Scene.Animation;

public sealed class AnimationComponent
{
    private const int MaximumMotionsPerTarget = 64;

    private static readonly ComponentSlot<TargetMap> s_targets = new();

    private TargetMap? _rootlessTargets;
    private readonly MotionStack _stack = new();

    internal HashSet<EngineInstance> ExcludedInstances { get; } = [];

    internal int NextScriptId { get; set; } = 0xED;

    public ScriptSet? LoadScriptSet(UtfEntry? root)
    {
        ScriptSet set = new(this);
        return root is UtfEntry files && set.Load(files) ? set : null;
    }

    public ScriptSet CreateScriptSet() => new(this);

    public bool ExcludeInstance(EngineInstance? instance) => instance != null && ExcludedInstances.Add(instance);

    public bool IsInstanceExcluded(EngineInstance? instance) => instance != null && ExcludedInstances.Contains(instance);

    public void IncludeInstance(EngineInstance? instance)
    {
        if (instance != null)
        {
            ExcludedInstances.Remove(instance);
        }
    }

    private void UpdateTarget(in Target target, TargetAffectors affectors, float seconds)
    {
        MotionList motions = affectors.Motions;

        MotionNode[] list = ArrayPool<MotionNode>.Shared.Rent(MaximumMotionsPerTarget);
        int listCount = 0;

        MotionNode? node = motions.First;
        while (node != null && listCount < MaximumMotionsPerTarget)
        {
            list[listCount++] = node;
            node = motions.NextOf(node);
        }

        for (int nodeIndex = 0; nodeIndex < listCount; nodeIndex++)
        {
            node = list[nodeIndex];

            if (node.Update(seconds) != ChannelObject.AnimationComplete)
            {
                continue;
            }

            if (node is TransitionNode transition)
            {
                if (transition.SpecialBlend)
                {
                    ChannelNode destination = (ChannelNode)node.RequiredPrevious;
                    destination.Channel.ChangePosition(target.LiveInstance?.Position ?? default);
                }

                if (transition.RemoveSource)
                {
                    motions.RemoveTransition(node, false);
                }
                else
                {
                    motions.Free(node);
                }
            }
            else if (node is ChannelNode channelNode)
            {
                MotionNode? next = node.Next;
                if (next != null)
                {
                    MotionNode? nextNext = next.Next;
                    if (next.Type == MotionNodeType.Transition || nextNext?.Type == MotionNodeType.Transition)
                    {
                        channelNode.Channel.Suspend();
                    }
                    else
                    {
                        motions.Free(node);
                    }
                }
                else
                {
                    MotionNode? previous = node.Previous;
                    if (previous != null)
                    {
                        TransitionNode back = new(affectors.TransitionDuration, true);

                        channelNode.Channel.Suspend();

                        motions.Unlink(node);
                        motions.Link(node, previous);

                        motions.Link(back);
                    }
                    else
                    {
                        channelNode.Channel.Suspend();
                        node.DeleteMe = true;
                    }
                }
            }
        }
        ArrayPool<MotionNode>.Shared.Return(list, clearArray: true);

        MotionStack stack = _stack;
        stack.Clear();
        for (node = motions.First; node != null; node = motions.NextOf(node))
        {
            stack.Push(node);
        }

        if (!stack.IsEmpty)
        {
            Span<float> state = stackalloc float[Pose.FloatCount];
            stack.Evaluate(state);
            stack.Clear();

            switch (target.Type)
            {
                case TargetType.Joint:
                    target.Instance?.SetJointState(state);
                    break;
                case TargetType.Object:
                    if (target.LiveInstance is EngineInstance instance)
                    {
                        instance.Position = Vector.From(state);
                        instance.Orientation = new Matrix3(Quaternion.From(state[Pose.OrientationOffset..]));
                    }
                    break;
                case TargetType.Event:
                    break;
                default:
                    throw new UnreachableException();
            }
        }

        node = motions.First;
        while (node != null)
        {
            MotionNode? next = motions.NextOf(node);
            if (node.DeleteMe)
            {
                motions.Free(node);
            }
            node = next;
        }
    }

    private void UpdateTargets(EngineInstance root, TargetMap map, float seconds)
    {
        for (bool more = map.FirstKey(out Target target); more; more = map.NextKey(target, out target))
        {
            if (!map.TryGetValue(target, out TargetAffectors? affectors))
            {
                continue;
            }

            UpdateTarget(target, affectors, seconds);

            if (affectors.Motions.Count == 0)
            {
                map.Remove(target);
            }
        }

        if (map.Count == 0)
        {
            root.Clear(s_targets);
        }
    }

    public void UpdateInstance(EngineInstance? root, float seconds)
    {
        if (root != null && root.TryGet(s_targets, out TargetMap? map))
        {
            UpdateTargets(root, map, seconds);
        }
    }

    internal void UnregisterTargetAffector(ChannelObject channel)
    {
        if (TargetsOf(channel.Root) is not TargetMap map)
        {
            return;
        }

        Target target = channel.Target;
        if (!map.TryGetValue(target, out TargetAffectors? affectors))
        {
            return;
        }

        MotionList motions = affectors.Motions;

        MotionNode? node = motions.First;
        while (node != null)
        {
            if (node is ChannelNode channelNode && channelNode.Channel == channel)
            {
                break;
            }
            node = motions.NextOf(node);
        }

        if (node != null)
        {
            if (node.IsTransitionSource)
            {
                PoseNode pose = new(target);
                motions.Link(pose, node.Next);

                if (pose.Next != null)
                {
                    ((TransitionNode)pose.Next.RequiredNext).RemoveSource = true;
                }
            }
            else if (node.IsTransitionDestination)
            {
                TransitionNode transition = (TransitionNode)node.Next;
                if (transition.IsTransitionSource)
                {
                    PoseNode pose = new(target);
                    motions.Link(pose, transition.Next);
                }

                motions.RemoveTransition(transition, false);
            }

            motions.Free(node);
        }

        if (motions.Count == 0)
        {
            map.Remove(target);
        }
    }

    internal void RegisterTargetAffector(ChannelObject channel, float transitionDuration, AnimationOptions options)
    {
        if (TargetsOf(channel.Root) is not TargetMap map)
        {
            map = new TargetMap();
            if (channel.Root == null)
            {
                _rootlessTargets = map;
            }
            else
            {
                channel.Root.Set(s_targets, map);
            }
        }
        Target target = channel.Target;
        TargetAffectors affectors = map.GetOrAdd(target);

        MotionList motions = affectors.Motions;

        for (MotionNode? node = motions.First; node != null; node = motions.NextOf(node))
        {
            if (node is ChannelNode channelNode && channelNode.Channel == channel)
            {
                return;
            }
        }

        MotionNode? transitionSource = null;

        if (transitionDuration > 0)
        {
            if (motions.Count == 0)
            {
                options = options with { Overlay = false };

                PoseNode pose = new(target);
                motions.Link(pose);

                transitionSource = pose;
            }
            else
            {
                transitionSource = motions.Last;
            }
        }
        else if (motions.Count != 0)
        {
            for (MotionNode? node = motions.First; node != null; node = motions.NextOf(node))
            {
                (node as ChannelNode)?.Channel.Finish();
            }
            motions.Free();
        }

        ChannelNode added = new(channel);
        motions.Link(added);

        if (transitionSource != null)
        {
            TransitionNode transitionNode = new(transitionDuration);

            if (options.Overlay)
            {
                transitionNode.RemoveSource = false;
            }

            motions.Link(transitionNode);
            affectors.TransitionDuration = transitionDuration;

            if (channel.Target.Type == TargetType.Object &&
                (options.TranslationBlendX || options.TranslationBlendY || options.TranslationBlendZ))
            {
                Vector destinationMove = added.GetTranslation(transitionDuration);
                transitionNode.SpecialBlend = true;
                transitionNode.StartPosition = channel.Target.LiveInstance?.Position ?? default;
                transitionNode.SourceVelocity = transitionSource.GetTranslation(transitionDuration) * transitionNode.InverseDuration;

                Vector destinationVelocity = destinationMove * transitionNode.InverseDuration;

                transitionNode.VelocityChange = destinationVelocity - transitionNode.SourceVelocity;
            }
        }
    }

    private static ChannelObject? Find(ChannelObject? channel) => channel is { IsRegistered: true } ? channel : null;

    private ChannelObject? Connect(ChannelObject? channel, in Target target, EngineInstance? root)
    {
        if (channel != null && channel.SetTarget(target, root))
        {
            channel.IsRegistered = true;
            return channel;
        }
        return null;
    }

    public ChannelObject? CreateChannelInstance(IVirtualChannel? control, ChannelDataType dataType, in Target target, EngineInstance? root)
    {
        if (control == null)
        {
            return null;
        }
        return Connect(ChannelObject.Create(dataType, null, control), target, root);
    }

    public bool DestroyChannelInstance(ChannelObject? channel)
    {
        if (Find(channel) is not ChannelObject found)
        {
            return false;
        }
        UnregisterTargetAffector(found);
        found.IsRegistered = false;
        return true;
    }

    public bool Start(ChannelObject? channel, StartParameters? parameters)
    {
        if (Find(channel) is not ChannelObject found || parameters == null)
        {
            return false;
        }

        bool result = found.Start(parameters);
        if (result)
        {
            RegisterTargetAffector(found, parameters.TransitionDuration, parameters.Options);
        }
        return result;
    }

    public bool ChannelInUse(ChannelObject? channel)
    {
        if (Find(channel) is not ChannelObject found ||
            TargetsOf(found.Root) is not TargetMap map ||
            !map.TryGetValue(found.Target, out TargetAffectors? affectors))
        {
            return false;
        }

        for (MotionNode? node = affectors.Motions.First; node != null; node = affectors.Motions.NextOf(node))
        {
            if (node is ChannelNode channelNode && channelNode.Channel == found)
            {
                return true;
            }
        }
        return false;
    }

    internal TargetMap? TargetsOf(EngineInstance? root) => root == null ? _rootlessTargets : root.TryGet(s_targets, out TargetMap? map) ? map : null;
}
