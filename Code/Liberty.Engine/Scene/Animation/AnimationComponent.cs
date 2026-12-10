using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Mathematics;
using Liberty.Files.FileSystems;
using Liberty.Platform;

namespace Liberty.Engine.Scene.Animation;

internal sealed class TargetAffectors
{
    public MotionList Motions { get; } = new();

    public float TransitionDuration { get; set; }
}

internal sealed class TargetMap
{
    private readonly SortedSet<Target> keys = [];
    private readonly Dictionary<Target, TargetAffectors> values = [];

    public int Count => values.Count;

    public bool TryGetValue(Target key, [MaybeNullWhen(false)] out TargetAffectors value) => values.TryGetValue(key, out value);

    public TargetAffectors GetOrAdd(Target key)
    {
        if (!values.TryGetValue(key, out TargetAffectors? value))
        {
            value = new TargetAffectors();
            values.Add(key, value);
            keys.Add(key);
        }
        return value;
    }

    public bool Remove(Target key) => values.Remove(key) && keys.Remove(key);

    public bool FirstKey(out Target key)
    {
        key = keys.Min;
        return keys.Count != 0;
    }

    public bool NextKey(Target after, out Target key)
    {
        if (keys.Count != 0 && after.CompareTo(keys.Max) < 0)
        {
            foreach (Target next in keys.GetViewBetween(after, keys.Max))
            {
                if (next.CompareTo(after) > 0)
                {
                    key = next;
                    return true;
                }
            }
        }
        key = default;
        return false;
    }
}

public sealed class AnimationComponent : ISceneComponent
{
    private const int MaximumMotionsPerTarget = 64;

    private readonly SortedDictionary<int, (Script Script, ScriptSet Set)> instances = [];

    private readonly Dictionary<int, ChannelObject> channels = [];
    private int nextChannel = 1;

    private readonly Dictionary<int, TargetMap> targets = [];

    private readonly HashSet<int> excludedInstances = [];

    private int nextInstance = 0xED;

    private SceneEngine? engine;

    public bool Initialize(SceneEngine sceneEngine)
    {
        engine = sceneEngine;
        return true;
    }

    public ScriptSet? CreateScriptSetArchetype(FileSystem files)
    {
        ScriptSet set = new();
        return set.Load(files) == GenResult.Ok ? set : null;
    }

    public ScriptSet CreateEmptyScriptSetArchetype() => new();

    public GenResult LoadScripts(ScriptSet? set, FileSystem files, IReadOnlyList<string?> names) =>
        set != null ? set.LoadSubset(files, names) : GenResult.Generic;

    public GenResult RemoveScripts(ScriptSet? set, IReadOnlyList<string?> names) =>
        set != null ? set.UnloadSubset(names) : GenResult.Generic;

    public void ReleaseScriptSetArchetype(ScriptSet? set)
    {
    }

    public float GetDuration(ScriptSet? set, string? name)
    {
        if (set != null && set.Scripts.TryGetValue(PartName.Of(name).Crc, out ScriptArchetype? script))
        {
            return script.Duration;
        }
        return -1.0f;
    }

    public void EnumerateScripts(Action<string>? callback, ScriptSet? set)
    {
        if (callback != null && set != null)
        {
            foreach (ScriptArchetype script in set.Scripts.Values)
            {
                callback(script.Name);
            }
        }
    }

    public GenResult EnumerateScriptsInFile(Action<string> callback, FileSystem files) => ScriptSet.EnumerateScripts(callback, files);

    public bool GetScriptStartHeight(ScriptSet? set, string? name, out float startHeight)
    {
        startHeight = 0;
        if (set == null)
        {
            return false;
        }
        bool result = set.Scripts.TryGetValue(PartName.Of(name).Crc, out ScriptArchetype? script) && script.StartHeightValid;
        if (result)
        {
            startHeight = script!.StartHeight;
        }
        return result;
    }

    private Script? FindInstance(int instance) => instances.TryGetValue(instance, out (Script Script, ScriptSet Set) found) ? found.Script : null;

    public int CreateScriptInstance(ScriptSet? set, int root, string? name, IAnimationEventHandler? handler = null, nint userData = 0)
    {
        if (set == null || !set.Scripts.TryGetValue(PartName.Of(name).Crc, out ScriptArchetype? archetype))
        {
            return -1;
        }

        Script script = new(engine, archetype);
        script.Connect(engine!, root, handler, userData, excludedInstances);

        foreach (ChannelObject? channel in script.Channels)
        {
            AddChannel(channel!);
        }

        int instance = nextInstance++;
        instances.Add(instance, (script, set));
        return instance;
    }

    public void ReleaseScriptInstance(int instance)
    {
        if (FindInstance(instance) is not Script script)
        {
            return;
        }

        foreach (ChannelObject? channel in script.Channels)
        {
            UnregisterTargetAffector(channel!);
            channels.Remove(channel!.Id);
        }

        script.Free();
        instances.Remove(instance);
    }

    public int ScriptStart(int instance, uint flags = AnimationFlags.Forward, float time = AnimationTime.Current, float scale = 1.0f,
        float transitionDuration = 0.0f, float weight = 1.0f, float translationScale = 1.0f, Transform? start = null)
    {
        if (FindInstance(instance) is not Script script)
        {
            return -1;
        }

        int result = script.Start(flags, time, scale, transitionDuration, weight, translationScale, start);
        if (result != -1)
        {
            foreach (ChannelObject? channel in script.Channels)
            {
                RegisterTargetAffector(channel!, transitionDuration, flags);
            }
        }
        return result;
    }

    public void ScriptStop(int instance)
    {
        if (FindInstance(instance) is not Script script)
        {
            return;
        }

        script.Stop();

        foreach (ChannelObject? channel in script.Channels)
        {
            UnregisterTargetAffector(channel!);
        }
    }

    public float GetCurrentTime(int instance) => FindInstance(instance)?.CurrentTime ?? -1;

    public bool ScriptIsDone(int instance) => FindInstance(instance)?.AllChannelsFinished(this) ?? false;

    public void ChangeScriptPosition(int instance, in Vector position)
    {
        if (FindInstance(instance) is Script script && targets.TryGetValue(script.Root, out TargetMap? map))
        {
            script.ChangePosition(position, map);
        }
    }

    public void ChangeScriptOrientation(int instance, in Matrix3 orientation)
    {
        if (FindInstance(instance) is Script script && targets.TryGetValue(script.Root, out TargetMap? map))
        {
            script.ChangeOrientation(orientation, map);
        }
    }

    public bool ScriptContainsChannel(int instance, ChannelObject? channel) => FindInstance(instance)?.ContainsChannel(channel) ?? false;

    public bool GetRootData(int instance, out Vector absolute, out Vector offset)
    {
        absolute = offset = default;
        return FindInstance(instance)?.GetRootData(out absolute, out offset) ?? false;
    }

    public void AdjustStartPosition(int instance, in Vector delta)
    {
        if (FindInstance(instance) is Script script && targets.TryGetValue(script.Root, out TargetMap? map))
        {
            script.AdjustStartPosition(delta, map);
        }
    }

    public float GetDuration(int instance) => FindInstance(instance)?.Archetype.Duration ?? 0;

    public bool GetInstanceName(int instance, out string? name)
    {
        name = null;
        if (!instances.TryGetValue(instance, out (Script Script, ScriptSet Set) found))
        {
            return false;
        }
        foreach (ScriptArchetype script in found.Set.Scripts.Values)
        {
            if (script == found.Script.Archetype)
            {
                name = script.Name;
                return true;
            }
        }
        return false;
    }

    public bool GetScriptStartHeight(int instance, out float startHeight)
    {
        startHeight = 0;
        if (FindInstance(instance) is Script script && script.Archetype.StartHeightValid)
        {
            startHeight = script.Archetype.StartHeight;
            return true;
        }
        return false;
    }

    public ChannelObject? FindChannel(int instance, in Target target) => FindInstance(instance)?.FindChannel(target);

    public GenResult EnumerateChannels(Func<ChannelObject, bool> callback, int instance)
    {
        if (FindInstance(instance) is not Script script)
        {
            return GenResult.Generic;
        }
        foreach (ChannelObject? channel in script.Channels)
        {
            if (!callback(channel!))
            {
                break;
            }
        }
        return GenResult.Ok;
    }

    public GenResult ExcludeInstance(int instance)
    {
        if (instance == SceneEngine.InvalidIndex)
        {
            return GenResult.Generic;
        }
        return excludedInstances.Add(instance) ? GenResult.Ok : GenResult.Generic;
    }

    public GenResult IsInstanceExcluded(int instance, out bool excluded)
    {
        excluded = excludedInstances.Contains(instance);
        return GenResult.Ok;
    }

    public GenResult IncludeInstance(int instance) => excludedInstances.Remove(instance) ? GenResult.Ok : GenResult.Generic;

    public bool GetRootOffset(int instance, out Vector offset, uint flags = AnimationFlags.Forward, float time = AnimationTime.Current,
        float scale = 1.0f, float transitionDuration = 0.0f, float weight = 1.0f, float translationScale = 1.0f)
    {
        offset = default;
        bool result = false;

        if (FindInstance(instance) is Script script &&
            script.Start(flags, time, scale, transitionDuration, weight, translationScale, null) != -1)
        {
            if (script.GetRootData(out _, out offset))
            {
                result = true;
            }
            script.Stop();
        }
        return result;
    }

    private void UpdateTarget(in Target target, TargetAffectors affectors, float dt)
    {
        SceneEngine scene = engine!;
        MotionList motions = affectors.Motions;

        MotionNode[] list = new MotionNode[MaximumMotionsPerTarget];
        int listCount = 0;

        MotionNode? node = motions.First;
        while (node != null && listCount < MaximumMotionsPerTarget)
        {
            list[listCount++] = node;
            node = motions.NextOf(node);
        }

        for (int l = 0; l < listCount; l++)
        {
            node = list[l];

            if (node.Update(dt) != ChannelObject.AnimationComplete)
            {
                continue;
            }

            if (node is TransitionNode transition)
            {
                if (transition.SpecialBlend)
                {
                    ChannelNode destination = (ChannelNode)node.Previous!;
                    destination.Channel.ChangePosition(scene.GetPosition(target.Instance));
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

        MotionStack stack = new();
        for (node = motions.First; node != null; node = motions.NextOf(node))
        {
            stack.Push(node);
        }

        if (!stack.IsEmpty)
        {
            Span<float> u = stackalloc float[7];
            stack.Evaluate(u);

            switch (target.Type)
            {
                case TargetType.Joint:
                    scene.SetJointState(target.Instance, JointStateType.Basic, u);
                    break;
                case TargetType.Object:
                    scene.SetPosition(target.Instance, Vector.From(u));
                    scene.SetOrientation(target.Instance, new Matrix3(Quaternion.From(u[3..])));
                    break;
                case TargetType.Event:
                    break;
                default:
                    Log.Fatal("Unknown data type!\n");
                    break;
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

    private void UpdateTargets(int root, TargetMap map, float dt)
    {
        for (bool more = map.FirstKey(out Target target); more; more = map.NextKey(target, out target))
        {
            if (!map.TryGetValue(target, out TargetAffectors? affectors))
            {
                continue;
            }

            UpdateTarget(target, affectors, dt);

            if (affectors.Motions.Count == 0)
            {
                map.Remove(target);
            }
        }

        if (map.Count == 0)
        {
            targets.Remove(root);
        }
    }

    public void UpdateInstance(int root, float dt)
    {
        if (root != SceneEngine.InvalidIndex && targets.TryGetValue(root, out TargetMap? map))
        {
            UpdateTargets(root, map, dt);
        }
    }

    private void UnregisterTargetAffector(ChannelObject channel)
    {
        if (!targets.TryGetValue(channel.Root, out TargetMap? map))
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
                PoseNode pose = new(engine!, target);
                motions.Link(pose, node.Next);

                if (pose.Next != null)
                {
                    ((TransitionNode)pose.Next.Next!).RemoveSource = true;
                }
            }
            else if (node.IsTransitionDestination)
            {
                TransitionNode transition = (TransitionNode)node.Next!;
                if (transition.IsTransitionSource)
                {
                    PoseNode pose = new(engine!, target);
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

    private void RegisterTargetAffector(ChannelObject channel, float transitionDuration, uint flags)
    {
        SceneEngine scene = engine!;
        if (!targets.TryGetValue(channel.Root, out TargetMap? map))
        {
            map = new TargetMap();
            targets.Add(channel.Root, map);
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

        bool transition = transitionDuration > 0;
        if (transition)
        {
            if (motions.Count == 0)
            {
                flags &= ~AnimationFlags.Overlay;

                PoseNode pose = new(scene, target);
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

        if (transition)
        {
            TransitionNode transitionNode = new(transitionDuration);

            if ((flags & AnimationFlags.Overlay) != 0)
            {
                transitionNode.RemoveSource = false;
            }

            motions.Link(transitionNode);
            affectors.TransitionDuration = transitionDuration;

            if (channel.Target.Type == TargetType.Object &&
                (flags & (AnimationFlags.TranslationBlendX | AnimationFlags.TranslationBlendY | AnimationFlags.TranslationBlendZ)) != 0)
            {
                Vector destinationMove = added.GetTranslation(transitionDuration);
                transitionNode.SpecialBlend = true;
                transitionNode.StartPosition = scene.GetPosition(channel.Target.Instance);
                transitionNode.Velocity0 = transitionSource!.GetTranslation(transitionDuration) * transitionNode.InverseDuration;

                Vector v1 = destinationMove * transitionNode.InverseDuration;

                transitionNode.VelocityChange = v1 - transitionNode.Velocity0;
            }
        }
    }

    private ChannelObject? Find(ChannelObject? channel) => channel != null && channels.TryGetValue(channel.Id, out ChannelObject? found) && found == channel ? channel : null;

    private void AddChannel(ChannelObject channel)
    {
        channel.Id = nextChannel++;
        channels.Add(channel.Id, channel);
    }

    public ChannelObject? GetChannel(int id) => channels.GetValueOrDefault(id);

    private ChannelObject? MakeChannel(uint dataType, Func<ChannelObject> floatStream, Func<ChannelObject> vectorStream,
        Func<ChannelObject> quaternionStream, Func<ChannelObject> fullStream, Func<ChannelObject> eventChannel)
    {
        switch (dataType)
        {
            case ChannelArchetype.Float:
                return floatStream();
            case ChannelArchetype.VectorType:
                return vectorStream();
            case ChannelArchetype.QuaternionType:
                return quaternionStream();
            case ChannelArchetype.VectorType | ChannelArchetype.QuaternionType:
                return fullStream();
            case ChannelArchetype.Event:
                return eventChannel();
            default:
                Log.Fatal("Unknown data type!\n");
                return null;
        }
    }

    private ChannelObject? Connect(ChannelObject? channel, in Target target, int root)
    {
        if (channel != null && channel.SetTarget(target, root))
        {
            AddChannel(channel);
            return channel;
        }
        return null;
    }

    public ChannelObject? CreateChannelInstance(IVirtualChannel? control, uint dataType, in Target target, int root)
    {
        if (control == null)
        {
            return null;
        }
        return Connect(MakeChannel(dataType, () => new FloatStream(engine, control), () => new VectorStream(engine, control),
            () => new QuaternionStream(engine, control), () => new FullStream(engine, control), () => new ChannelObject(engine, control)),
            target, root);
    }

    public GenResult DestroyChannelInstance(ChannelObject? channel)
    {
        if (Find(channel) is not ChannelObject found)
        {
            return GenResult.Generic;
        }
        UnregisterTargetAffector(found);
        channels.Remove(found.Id);
        return GenResult.Ok;
    }

    public GenResult GetChannelArchetype(ChannelObject? channel, out ChannelArchetype? archetype)
    {
        archetype = Find(channel)?.Archetype;
        return Find(channel) != null ? GenResult.Ok : GenResult.Generic;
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
            RegisterTargetAffector(found, parameters.TransitionDuration, parameters.Flags);
        }
        return result;
    }

    public bool ChannelInUse(ChannelObject? channel)
    {
        if (Find(channel) is not ChannelObject found ||
            !targets.TryGetValue(found.Root, out TargetMap? map) ||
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

    public Target GetChannelTarget(ChannelObject? channel) => Find(channel)?.Target ?? new Target();
}
