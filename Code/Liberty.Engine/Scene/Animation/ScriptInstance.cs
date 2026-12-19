using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Engine.Scene.Animation;

public sealed class ScriptInstance : IDisposable
{
    private readonly AnimationComponent _animation;

    private readonly List<ChannelObject> _channels = [];

    private ChannelObject? _longest;

    private bool _released;

    internal ScriptInstance(AnimationComponent animation, ScriptArchetype archetype, int id)
    {
        _animation = animation;
        Archetype = archetype;
        Id = id;
    }

    public int Id { get; }

    public IReadOnlyList<ChannelObject> Channels => _channels;

    public string Name => Archetype.Name;

    public float Duration => _released ? 0 : Archetype.Duration;

    public float CurrentTime => _longest?.CurrentTime ?? -1.0f;

    public bool IsDone
    {
        get
        {
            if (_released)
            {
                return false;
            }
            foreach (ChannelObject channel in _channels)
            {
                if (channel.DataType != ChannelDataType.Event && _animation.ChannelInUse(channel))
                {
                    return false;
                }
            }
            return true;
        }
    }

    internal ScriptArchetype Archetype { get; }

    internal EngineInstance? Root { get; private set; }

    public bool TryGetStartHeight(out float startHeight)
    {
        bool valid = !_released && Archetype.StartHeightValid;
        startHeight = valid ? Archetype.StartHeight : 0;
        return valid;
    }

    public int Start(AnimationOptions options = default, float time = AnimationTime.Current, float scale = 1.0f, float transitionDuration = 0.0f,
        float weight = 1.0f, float translationScale = 1.0f, Transform? start = null)
    {
        if (_released)
        {
            return -1;
        }
        int result = StartChannels(options, time, scale, transitionDuration, weight, translationScale, start);
        if (result != -1)
        {
            foreach (ChannelObject channel in _channels)
            {
                _animation.RegisterTargetAffector(channel, transitionDuration, options);
            }
        }
        return result;
    }

    public void Stop()
    {
        SuspendChannels();
        foreach (ChannelObject channel in _channels)
        {
            _animation.UnregisterTargetAffector(channel);
        }
    }

    public void Dispose()
    {
        foreach (ChannelObject channel in _channels)
        {
            _animation.UnregisterTargetAffector(channel);
            channel.IsRegistered = false;
        }
        _channels.Clear();
        _longest = null;
        _released = true;
    }

    public bool GetRootOffset(out Vector offset, AnimationOptions options = default, float time = AnimationTime.Current, float scale = 1.0f,
        float transitionDuration = 0.0f, float weight = 1.0f, float translationScale = 1.0f)
    {
        offset = default;
        if (StartChannels(options, time, scale, transitionDuration, weight, translationScale, null) == -1)
        {
            return false;
        }
        bool found = GetRootData(out _, out offset);
        SuspendChannels();
        return found;
    }

    internal void Connect(EngineInstance? root, IAnimationEventHandler? handler, ISet<EngineInstance> excluded)
    {
        Root = root;

        _longest = null;
        float longestDuration = -1.0f;

        foreach (ChannelMapping mapping in Archetype.Channels)
        {
            ChannelObject? channel = mapping.Archetype == null ? null : ChannelObject.Create(mapping.Archetype.DataType, mapping.Archetype, null);
            bool isExcluded = false;

            if (channel == null || !BuildTarget(out Target target, root, mapping, handler, excluded, out isExcluded) ||
                !channel.SetTarget(target, root))
            {
                if (!isExcluded)
                {
                    if (mapping.Child != 0)
                    {
                        Log.Warning($"{Archetype.Name} failed to map JOINT (parent: {mapping.ParentName}, child: {mapping.ChildName}) channel.\n");
                    }
                    else if (mapping.Parent != 0)
                    {
                        Log.Warning($"{Archetype.Name} failed to map OBJECT ({mapping.ParentName}) channel.\n");
                    }
                }
            }
            else
            {
                float duration = channel.Duration;
                if (longestDuration < duration)
                {
                    _longest = channel;
                    longestDuration = duration;
                }
                channel.IsRegistered = true;
                _channels.Add(channel);
            }
        }
    }

    private static EngineInstance? FindObject(EngineInstance? root, string name)
    {
        if (root == null)
        {
            return null;
        }

        if (root.PartName.SafeName == name)
        {
            return root;
        }

        foreach (EngineInstance child in root.Descendants)
        {
            if (child.PartName.SafeName == name)
            {
                return child;
            }
        }
        return null;
    }

    private static bool BuildTarget(out Target target, EngineInstance? root, ChannelMapping mapping, IAnimationEventHandler? handler,
        ISet<EngineInstance> excludedInstances, out bool excluded)
    {
        excluded = false;
        target = new Target();

        if (root == null && handler == null)
        {
            target = new Target { Type = TargetType.Joint };
            return false;
        }

        bool result = false;

        if (mapping.Child != 0)
        {
            EngineInstance? child = FindObject(root, mapping.ChildName);
            if (child != null)
            {
                excluded = excludedInstances.Contains(child);
                if (!excluded)
                {
                    EngineInstance? parent = child.Parent;
                    if (parent != null)
                    {
                        result = mapping.Parent == parent.PartName.Crc;
                        if (result)
                        {
                            target.Type = TargetType.Joint;
                            target.Instance = child;
                            target.EventHandler = handler;
                        }
                    }
                }
            }
        }
        else if (mapping.Parent != 0)
        {
            EngineInstance? instance = FindObject(root, mapping.ParentName) ?? root;

            excluded = instance != null && excludedInstances.Contains(instance);
            result = !excluded;

            if (result)
            {
                target.Instance = instance;
                target.Type = TargetType.Object;
                target.EventHandler = handler;
            }
        }
        else
        {
            target.Instance = root;
            target.Type = TargetType.Event;
            result = handler != null;
            target.EventHandler = handler;
        }
        return result;
    }

    private int StartChannels(AnimationOptions options, float time, float scale, float transitionDuration, float weight, float translationScale, Transform? start)
    {
        int result = 0;

        StartParameters parameters = new()
        {
            Options = options with { Backwards = false },
            TimeScale = (options.Backwards ? -1.0f : 1.0f) * Math.Abs(scale),
            TransitionDuration = transitionDuration,
            Weight = weight,
            TranslationScale = translationScale,
            Transform = start,
            StartTime = time,
        };

        if (options.Backwards)
        {
            float duration = -1;
            foreach (ChannelObject channel in _channels)
            {
                if (duration < 0.0f)
                {
                    duration = channel.Duration;
                }
                else if (duration != channel.Duration)
                {
                    result = 1;
                }
            }
        }

        foreach (ChannelObject channel in _channels)
        {
            if (!channel.Start(parameters))
            {
                result = -1;
            }
        }
        return result;
    }

    private void SuspendChannels()
    {
        foreach (ChannelObject channel in _channels)
        {
            channel.Suspend();
        }
    }

    public bool ContainsChannel(ChannelObject? channel) => channel != null && _channels.Contains(channel);

    public bool GetRootData(out Vector absolute, out Vector offset)
    {
        foreach (ChannelObject channel in _channels)
        {
            if (channel.DataType is ChannelDataType.Vector or ChannelDataType.VectorAndQuaternion)
            {
                channel.GetCurrentOffset(out absolute, out offset);
                return true;
            }
        }
        absolute = default;
        offset = default;
        return false;
    }

    public void ChangePosition(in Vector position)
    {
        if (_animation.TargetsOf(Root) is not TargetMap targets)
        {
            return;
        }
        Vector newPosition = position;
        foreach (ChannelObject channel in _channels)
        {
            channel.ChangePosition(newPosition);
            ChangePoses(channel, targets, pose => newPosition.CopyTo(pose.Data));
        }
    }

    public void ChangeOrientation(in Matrix3 orientation)
    {
        if (_animation.TargetsOf(Root) is not TargetMap targets)
        {
            return;
        }
        Matrix3 newOrientation = orientation;
        Quaternion newRotation = new(orientation);
        foreach (ChannelObject channel in _channels)
        {
            channel.ChangeOrientation(newOrientation);
            ChangePoses(channel, targets, pose => newRotation.CopyTo(pose.Data.AsSpan(Pose.OrientationOffset)));
        }
    }

    public void AdjustStartPosition(in Vector delta)
    {
        if (_animation.TargetsOf(Root) is not TargetMap targets)
        {
            return;
        }
        Vector offset = delta;
        foreach (ChannelObject channel in _channels)
        {
            channel.AdjustStartPosition(offset);
            ChangePoses(channel, targets, pose =>
            {
                pose.Data[0] += offset.X;
                pose.Data[1] += offset.Y;
                pose.Data[2] += offset.Z;
            });
        }
    }

    private static void ChangePoses(ChannelObject channel, TargetMap targets, Action<PoseNode> change)
    {
        Target target = channel.Target;
        if (target.Type == TargetType.Object && targets.TryGetValue(target, out TargetAffectors? affectors))
        {
            for (MotionNode? node = affectors.Motions.First; node != null; node = node.Next)
            {
                if (node is PoseNode pose)
                {
                    change(pose);
                }
            }
        }
    }
}
