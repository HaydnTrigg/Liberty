using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Engine.Scene.Animation;

internal sealed class Script
{
    private const AnimationFlags KeptFlags = AnimationFlags.Loop | AnimationFlags.Oscillate | AnimationFlags.TranslationBlendX |
        AnimationFlags.TranslationBlendY | AnimationFlags.TranslationBlendZ | AnimationFlags.NoTranslationOffset | AnimationFlags.Overlay;

    private ChannelObject? _longest;

    public Script(SceneEngine? engine, ScriptArchetype archetype)
    {
        Archetype = archetype;

        foreach (ChannelMapping mapping in archetype.Channels)
        {
            ChannelArchetype? channel = mapping.Archetype;
            Channels.Add((channel?.DataType ?? 0) switch
            {
                ChannelArchetype.Float => new FloatStream(engine, channel),
                ChannelArchetype.VectorType => new VectorStream(engine, channel),
                ChannelArchetype.QuaternionType => new QuaternionStream(engine, channel),
                ChannelArchetype.QuaternionType | ChannelArchetype.VectorType => new FullStream(engine, channel),
                ChannelArchetype.Event => new ChannelObject(engine, channel),
                _ => null,
            });
        }
    }

    public ScriptArchetype Archetype { get; }

    public int Root { get; private set; } = SceneEngine.InvalidIndex;

    public List<ChannelObject?> Channels { get; } = [];

    public void Connect(SceneEngine engine, int root, IAnimationEventHandler? handler, nint userData, ISet<int> excluded)
    {
        Root = root;

        _longest = null;
        float longestDuration = -1.0f;

        int mappingIndex = 0;
        for (int index = 0; index < Channels.Count; mappingIndex++)
        {
            ChannelObject? channel = Channels[index];
            ChannelMapping mapping = Archetype.Channels[mappingIndex];
            bool isExcluded = false;

            if (channel == null || !BuildTarget(engine, out Target target, root, mapping, handler, userData, excluded, out isExcluded) ||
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

                Channels.RemoveAt(index);
            }
            else
            {
                float duration = mapping.Archetype!.Duration;
                if (longestDuration < duration)
                {
                    _longest = channel;
                    longestDuration = duration;
                }
                index++;
            }
        }
    }

    private static int FindObject(SceneEngine engine, int root, string name)
    {
        if (engine.GetInstancePartName(root).SafeName == name)
        {
            return root;
        }

        int child = SceneEngine.InvalidIndex;
        while ((child = engine.GetInstanceChildNext(root, EngineFlags.None, child)) != SceneEngine.InvalidIndex)
        {
            if (engine.GetInstancePartName(child).SafeName == name)
            {
                return child;
            }
        }
        return SceneEngine.InvalidIndex;
    }

    private static bool BuildTarget(SceneEngine engine, out Target target, int root, ChannelMapping mapping, IAnimationEventHandler? handler,
        nint userData, ISet<int> excludedInstances, out bool excluded)
    {
        excluded = false;
        target = new Target();

        if (root == SceneEngine.InvalidIndex && handler == null)
        {
            target = new Target { Type = TargetType.Joint, Instance = 0 };
            return false;
        }

        bool result = false;
        target.UserData = userData;

        if (mapping.Child != 0)
        {
            int child = FindObject(engine, root, mapping.ChildName);
            if (child != SceneEngine.InvalidIndex)
            {
                excluded = excludedInstances.Contains(child);
                if (!excluded)
                {
                    int parent = engine.GetInstanceParent(child);
                    if (parent != SceneEngine.InvalidIndex)
                    {
                        result = mapping.Parent == engine.GetInstancePartName(parent).Crc;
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
            int instance = FindObject(engine, root, mapping.ParentName);
            if (instance == SceneEngine.InvalidIndex)
            {
                instance = root;
            }

            excluded = excludedInstances.Contains(instance);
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

    private IEnumerable<ChannelObject> Connected
    {
        get
        {
            foreach (ChannelObject? channel in Channels)
            {
                yield return channel!;
            }
        }
    }

    public int Start(AnimationFlags flags, float time, float scale, float transitionDuration, float weight, float translationScale, Transform? start)
    {
        int result = 0;

        StartParameters parameters = new()
        {
            Flags = flags & KeptFlags,
            TimeScale = ((flags & AnimationFlags.Backwards) != 0 ? -1.0f : 1.0f) * Math.Abs(scale),
            TransitionDuration = transitionDuration,
            Weight = weight,
            TranslationScale = translationScale,
            Transform = start,
            StartTime = time,
        };

        if ((flags & AnimationFlags.Backwards) != 0)
        {
            float duration = -1;
            foreach (ChannelObject channel in Connected)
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

        foreach (ChannelObject channel in Connected)
        {
            if (!channel.Start(parameters))
            {
                result = -1;
            }
        }
        return result;
    }

    public void Stop()
    {
        foreach (ChannelObject channel in Connected)
        {
            channel.Suspend();
        }
    }

    public float CurrentTime => _longest?.CurrentTime ?? -1.0f;

    public void Free()
    {
        Channels.Clear();
        _longest = null;
    }

    public ChannelObject? FindChannel(in Target target)
    {
        foreach (ChannelObject channel in Connected)
        {
            if (channel.Target == target)
            {
                return channel;
            }
        }
        return null;
    }

    public bool AllChannelsFinished(AnimationComponent animation)
    {
        foreach (ChannelObject channel in Connected)
        {
            if (channel.DataType != ChannelArchetype.Event && animation.ChannelInUse(channel))
            {
                return false;
            }
        }
        return true;
    }

    public bool ContainsChannel(ChannelObject? channel) => channel != null && Channels.Contains(channel);

    public bool GetRootData(out Vector absolute, out Vector offset)
    {
        foreach (ChannelObject channel in Connected)
        {
            if ((channel.DataType & ChannelArchetype.VectorType) != 0)
            {
                channel.GetCurrentOffset(out absolute, out offset);
                return true;
            }
        }
        absolute = default;
        offset = default;
        return false;
    }

    public void ChangePosition(in Vector position, TargetMap targets)
    {
        Vector newPosition = position;
        foreach (ChannelObject channel in Connected)
        {
            channel.ChangePosition(newPosition);
            ChangePoses(channel, targets, pose => newPosition.CopyTo(pose.Data));
        }
    }

    public void ChangeOrientation(in Matrix3 orientation, TargetMap targets)
    {
        Matrix3 newOrientation = orientation;
        Quaternion newRotation = new(orientation);
        foreach (ChannelObject channel in Connected)
        {
            channel.ChangeOrientation(newOrientation);
            ChangePoses(channel, targets, pose => newRotation.CopyTo(pose.Data.AsSpan(3)));
        }
    }

    public void AdjustStartPosition(in Vector delta, TargetMap targets)
    {
        Vector offset = delta;
        foreach (ChannelObject channel in Connected)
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
