using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.FileSystems;
using Liberty.Platform;

namespace Liberty.Engine.Scene.Animation;

public sealed class AnimationComponent(SceneEngine engine) : ISceneComponent
{
    private const int MaximumMotionsPerTarget = 64;

    private readonly SortedDictionary<int, (Script Script, ScriptSet Set)> _instances = [];

    private readonly Dictionary<int, ChannelObject> _channels = [];
    private int _nextChannel = 1;

    private readonly Dictionary<int, TargetMap> _targets = [];

    private readonly HashSet<int> _excludedInstances = [];

    private int _nextInstance = 0xED;

    private SceneEngine Engine { get; } = engine;

    public bool Initialize(SceneEngine sceneEngine) => true;

    public ScriptSet? CreateScriptSetArchetype(FileSystem files)
    {
        ScriptSet set = new();
        return set.Load(files) == GeneralResult.Ok ? set : null;
    }

    public ScriptSet CreateEmptyScriptSetArchetype() => new();

    public void LoadScripts(ScriptSet? set, FileSystem files, IReadOnlyList<string?> names)
    {
        if (set != null)
        {
            set.LoadSubset(files, names);
        }
    }

    public void RemoveScripts(ScriptSet? set, IReadOnlyList<string?> names)
    {
        if (set != null)
        {
            set.UnloadSubset(names);
        }
    }

    public float GetDuration(ScriptSet? set, string? name)
    {
        if (set != null && set.Scripts.TryGetValue(PartName.FromName(name).Crc, out ScriptArchetype? script))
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

    public void EnumerateScriptsInFile(Action<string> callback, FileSystem files) => ScriptSet.EnumerateScripts(callback, files);

    public bool GetScriptStartHeight(ScriptSet? set, string? name, out float startHeight)
    {
        startHeight = 0;
        if (set != null && set.Scripts.TryGetValue(PartName.FromName(name).Crc, out ScriptArchetype? script) && script.StartHeightValid)
        {
            startHeight = script.StartHeight;
            return true;
        }
        return false;
    }

    private Script? FindInstance(int instance) => _instances.TryGetValue(instance, out (Script Script, ScriptSet Set) found) ? found.Script : null;

    public int CreateScriptInstance(ScriptSet? set, int root, string? name, IAnimationEventHandler? handler = null, nint userData = 0)
    {
        if (set == null || !set.Scripts.TryGetValue(PartName.FromName(name).Crc, out ScriptArchetype? archetype))
        {
            return -1;
        }

        Script script = new(archetype);
        script.Connect(Engine, root, handler, userData, _excludedInstances);

        foreach (ChannelObject channel in script.Channels)
        {
            AddChannel(channel);
        }

        int instance = _nextInstance++;
        _instances.Add(instance, (script, set));
        return instance;
    }

    public void ReleaseScriptInstance(int instance)
    {
        if (FindInstance(instance) is not Script script)
        {
            return;
        }

        foreach (ChannelObject channel in script.Channels)
        {
            UnregisterTargetAffector(channel);
            _channels.Remove(channel.Id);
        }

        script.Free();
        _instances.Remove(instance);
    }

    public int ScriptStart(int instance, AnimationOptions options = default, float time = AnimationTime.Current, float scale = 1.0f,
        float transitionDuration = 0.0f, float weight = 1.0f, float translationScale = 1.0f, Transform? start = null)
    {
        if (FindInstance(instance) is not Script script)
        {
            return -1;
        }

        int result = script.Start(options, time, scale, transitionDuration, weight, translationScale, start);
        if (result != -1)
        {
            foreach (ChannelObject channel in script.Channels)
            {
                RegisterTargetAffector(channel, transitionDuration, options);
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

        foreach (ChannelObject channel in script.Channels)
        {
            UnregisterTargetAffector(channel);
        }
    }

    public float GetCurrentTime(int instance) => FindInstance(instance)?.CurrentTime ?? -1;

    public bool ScriptIsDone(int instance) => FindInstance(instance)?.AllChannelsFinished(this) ?? false;

    public void ChangeScriptPosition(int instance, in Vector position)
    {
        if (FindInstance(instance) is Script script && _targets.TryGetValue(script.Root, out TargetMap? map))
        {
            script.ChangePosition(position, map);
        }
    }

    public void ChangeScriptOrientation(int instance, in Matrix3 orientation)
    {
        if (FindInstance(instance) is Script script && _targets.TryGetValue(script.Root, out TargetMap? map))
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
        if (FindInstance(instance) is Script script && _targets.TryGetValue(script.Root, out TargetMap? map))
        {
            script.AdjustStartPosition(delta, map);
        }
    }

    public float GetDuration(int instance) => FindInstance(instance)?.Archetype.Duration ?? 0;

    public bool GetInstanceName(int instance, out string? name)
    {
        name = null;
        if (!_instances.TryGetValue(instance, out (Script Script, ScriptSet Set) found))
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

    public void EnumerateChannels(Func<ChannelObject, bool> callback, int instance)
    {
        if (FindInstance(instance) is not Script script)
        {
            return;
        }
        foreach (ChannelObject channel in script.Channels)
        {
            if (!callback(channel))
            {
                break;
            }
        }
    }

    public GeneralResult ExcludeInstance(int instance)
    {
        if (instance == SceneEngine.InvalidIndex)
        {
            return GeneralResult.Generic;
        }
        return _excludedInstances.Add(instance) ? GeneralResult.Ok : GeneralResult.Generic;
    }

    public void IsInstanceExcluded(int instance, out bool excluded)
    {
        excluded = _excludedInstances.Contains(instance);
    }

    public void IncludeInstance(int instance)
    {
        _excludedInstances.Remove(instance);
    }

    public bool GetRootOffset(int instance, out Vector offset, AnimationOptions options = default, float time = AnimationTime.Current,
        float scale = 1.0f, float transitionDuration = 0.0f, float weight = 1.0f, float translationScale = 1.0f)
    {
        offset = default;
        bool result = false;

        if (FindInstance(instance) is Script script &&
            script.Start(options, time, scale, transitionDuration, weight, translationScale, null) != -1)
        {
            if (script.GetRootData(out _, out offset))
            {
                result = true;
            }
            script.Stop();
        }
        return result;
    }

    private void UpdateTarget(in Target target, TargetAffectors affectors, float seconds)
    {
        SceneEngine scene = Engine;
        MotionList motions = affectors.Motions;

        MotionNode[] list = new MotionNode[MaximumMotionsPerTarget];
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
            Span<float> state = new float[Pose.FloatCount];
            stack.Evaluate(state);

            switch (target.Type)
            {
                case TargetType.Joint:
                    scene.SetJointState(target.Instance, state);
                    break;
                case TargetType.Object:
                    scene.SetPosition(target.Instance, Vector.From(state));
                    scene.SetOrientation(target.Instance, new Matrix3(Quaternion.From(state[Pose.OrientationOffset..])));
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

    private void UpdateTargets(int root, TargetMap map, float seconds)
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
            _targets.Remove(root);
        }
    }

    public void UpdateInstance(int root, float seconds)
    {
        if (root != SceneEngine.InvalidIndex && _targets.TryGetValue(root, out TargetMap? map))
        {
            UpdateTargets(root, map, seconds);
        }
    }

    private void UnregisterTargetAffector(ChannelObject channel)
    {
        if (!_targets.TryGetValue(channel.Root, out TargetMap? map))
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
                PoseNode pose = new(Engine, target);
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
                    PoseNode pose = new(Engine, target);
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

    private void RegisterTargetAffector(ChannelObject channel, float transitionDuration, AnimationOptions options)
    {
        SceneEngine scene = Engine;
        if (!_targets.TryGetValue(channel.Root, out TargetMap? map))
        {
            map = new TargetMap();
            _targets.Add(channel.Root, map);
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
                transitionNode.StartPosition = scene.GetPosition(channel.Target.Instance);
                transitionNode.SourceVelocity = transitionSource.GetTranslation(transitionDuration) * transitionNode.InverseDuration;

                Vector destinationVelocity = destinationMove * transitionNode.InverseDuration;

                transitionNode.VelocityChange = destinationVelocity - transitionNode.SourceVelocity;
            }
        }
    }

    private ChannelObject? Find(ChannelObject? channel) => channel != null && _channels.TryGetValue(channel.Id, out ChannelObject? found) && found == channel ? channel : null;

    private void AddChannel(ChannelObject channel)
    {
        channel.Id = _nextChannel++;
        _channels.Add(channel.Id, channel);
    }

    private ChannelObject? MakeChannel(ChannelDataType dataType, Func<ChannelObject> floatStream, Func<ChannelObject> vectorStream,
        Func<ChannelObject> quaternionStream, Func<ChannelObject> fullStream, Func<ChannelObject> eventChannel)
    {
        switch (dataType)
        {
            case ChannelDataType.Float:
                return floatStream();
            case ChannelDataType.Vector:
                return vectorStream();
            case ChannelDataType.Quaternion:
                return quaternionStream();
            case ChannelDataType.VectorAndQuaternion:
                return fullStream();
            case ChannelDataType.Event:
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

    public ChannelObject? CreateChannelInstance(IVirtualChannel? control, ChannelDataType dataType, in Target target, int root)
    {
        if (control == null)
        {
            return null;
        }
        return Connect(MakeChannel(dataType, () => new FloatStream(Engine, control), () => new VectorStream(Engine, control),
            () => new QuaternionStream(Engine, control), () => new FullStream(Engine, control), () => new ChannelObject(Engine, control)),
            target, root);
    }

    public GeneralResult DestroyChannelInstance(ChannelObject? channel)
    {
        if (Find(channel) is not ChannelObject found)
        {
            return GeneralResult.Generic;
        }
        UnregisterTargetAffector(found);
        _channels.Remove(found.Id);
        return GeneralResult.Ok;
    }

    public GeneralResult GetChannelArchetype(ChannelObject? channel, out ChannelArchetype? archetype)
    {
        archetype = Find(channel)?.Archetype;
        return Find(channel) != null ? GeneralResult.Ok : GeneralResult.Generic;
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
            !_targets.TryGetValue(found.Root, out TargetMap? map) ||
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
