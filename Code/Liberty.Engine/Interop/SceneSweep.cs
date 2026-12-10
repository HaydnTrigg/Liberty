using System;
using System.Collections.Generic;
using System.Text;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.FileSystems;
using Liberty.Files.Ini;

namespace Liberty.Engine.Interop;

public sealed class SceneSweep
{
    public const int SampleCount = 64;

    public const int ChannelNumbers = HeaderNumbers + SampleCount * SampleNumbers;

    public const int ScriptSteps = 40;

    private const int HeaderNumbers = 2 + 2 * 8;
    private const int SampleNumbers = 24;
    private const float StepTime = 0.1f;

    private readonly SceneEngine engine = new();
    private readonly Hardpoints hardpoints;
    private readonly AnimationComponent animation;
    private readonly StringBuilder text = new();
    private readonly Dictionary<int, int> ordinals = [];
    private readonly List<string> scriptNames = [];
    private ScriptSet? scriptSet;
    private int archetype = SceneEngine.InvalidIndex;
    private int handlerCount;

    public SceneSweep()
    {
        engine.AddComponent("Animation", new AnimationComponent());
        engine.AddComponent("Hardpoint", new Hardpoints());
        hardpoints = engine.GetComponent<Hardpoints>()!;
        animation = engine.GetComponent<AnimationComponent>()!;
    }

    public int ScriptCount => scriptNames.Count;

    public string Load(string path, string name)
    {
        text.Clear();
        ordinals.Clear();
        scriptNames.Clear();
        handlerCount = 0;

        FileSystemFactory.Create(SceneFiles.Describe(path), out FileSystem? files);
        if (files == null)
        {
            Line("no file");
            return text.ToString();
        }

        archetype = engine.CreateArchetype(PartName.Of(name), files);
        files.Release();

        DescribeArchetype();

        FileSystemFactory.Create(SceneFiles.Describe(path), out FileSystem? scripts);
        scriptSet = scripts != null ? animation.CreateScriptSetArchetype(scripts) : null;
        scripts?.Release();

        Line($"scripts {(scriptSet != null ? "yes" : "no")}");
        animation.EnumerateScripts(scriptNames.Add, scriptSet);
        foreach (string script in scriptNames)
        {
            int channels = ChannelsOf(script).Count;
            bool hasHeight = animation.GetScriptStartHeight(scriptSet, script, out float height);
            Line($"script {script} duration {F(animation.GetDuration(scriptSet, script))} height {(hasHeight ? F(height) : "-")} channels {channels}");
        }
        return text.ToString();
    }

    private List<ChannelArchetype> ChannelsOf(string script)
    {
        List<ChannelArchetype> channels = [];
        if (scriptSet != null && scriptSet.Scripts.TryGetValue(PartName.Of(script).Crc, out ScriptArchetype? scriptArchetype))
        {
            foreach (ChannelMapping mapping in scriptArchetype.Channels)
            {
                if (mapping.Archetype != null)
                {
                    channels.Add(mapping.Archetype);
                }
            }
        }
        return channels;
    }

    private string NameOf(int archetypeId) => engine.GetArchetype(archetypeId)?.Name ?? "";

    private void DescribeArchetype()
    {
        Line($"archetype {(archetype != SceneEngine.InvalidIndex ? "yes" : "no")} compound {(engine.IsArchetypeCompound(archetype) ? 1 : 0)}");

        List<int> parts = [];
        engine.EnumerateArchetypeParts(archetype, (_, part) =>
        {
            parts.Add(part);
            return true;
        });

        foreach (int part in parts)
        {
            EngineArchetype partArchetype = engine.GetArchetype(part)!;
            Line($"part {engine.GetArchetypePartName(archetype, part)} file {partArchetype.Name} {partArchetype.Crc:X8}");
        }

        Span<float> floats = stackalloc float[JointInfo.FloatCount];
        foreach (ArchetypeJoint joint in engine.GetArchetype(archetype)?.Joints ?? [])
        {
            joint.Info.CopyTo(floats);
            Line($"joint {joint.Parent.Archetype!.Name} {joint.Child.Archetype!.Name} {(int)joint.Info.Type} {F(floats)}");
        }

        List<int> simple = parts.Count == 0 ? [archetype] : parts;
        foreach (int part in simple)
        {
            DescribeHardpoints(part);
        }
    }

    private void DescribeHardpoints(int part)
    {
        List<string> labels = [];
        hardpoints.EnumerateHardpoints(labels.Add, part);
        Line($"hardpoints {NameOf(part)} {labels.Count}");

        Span<float> floats = stackalloc float[17];
        foreach (string label in labels)
        {
            PartName name = PartName.Of(label);
            bool found = hardpoints.RetrieveHardpointInfo(part, name, out HardpointInfo info);
            info.Point.CopyTo(floats);
            info.Orientation.CopyTo(floats[3..]);
            info.Axis.CopyTo(floats[12..]);
            floats[15] = info.Min0;
            floats[16] = info.Max0;
            Line($"hp {label} {(found ? 1 : 0)} {(int)info.Type} {F(floats)}");
        }
    }

    public int Samples(int script, Span<uint> numbers)
    {
        uint[] samples = Samples(script);
        if (samples.Length > 0 && samples.Length <= numbers.Length)
        {
            samples.CopyTo(numbers);
        }
        return samples.Length;
    }

    public uint[] Samples(int script)
    {
        List<ChannelArchetype> channels = (uint)script < (uint)scriptNames.Count ? ChannelsOf(scriptNames[script]) : [];

        uint[] numbers = new uint[channels.Count * ChannelNumbers];
        int at = 0;
        Span<AnimationEvent> events = new AnimationEvent[ChannelObject.EventBufferSize];
        foreach (ChannelArchetype channel in channels)
        {
            int floats = ChannelArchetype.GetFrameSize(channel.DataType) / 4;
            numbers[at++] = channel.DataType;
            numbers[at++] = Bits(channel.Duration);
            for (int end = 0; end < 2; end++)
            {
                numbers[at++] = (uint)channel.GetDataAtExtreme(end != 0, out ReadOnlySpan<float> value);
                Put(numbers, ref at, value, floats);
            }

            float previous = 0.0f;
            for (int k = 0; k < SampleCount; k++)
            {
                float time = channel.Duration * k / 63.0f;

                numbers[at++] = (uint)channel.GetDataPair(time, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio);
                numbers[at++] = Bits(ratio);
                Put(numbers, ref at, baseValue, floats);
                Put(numbers, ref at, nextValue, floats);

                numbers[at++] = (uint)channel.GetTimedDataPair(time, out _, out _, out float baseTime, out float nextTime, out ratio);
                numbers[at++] = Bits(baseTime);
                numbers[at++] = Bits(nextTime);
                numbers[at++] = Bits(ratio);

                numbers[at++] = (uint)channel.GetEvents(previous, time, events, out uint count);
                numbers[at++] = count;
                numbers[at++] = (uint)channel.GetEventsAtTime(time, events, out count);
                numbers[at++] = count;

                previous = time;
            }
        }
        return numbers;
    }

    private static void Put(uint[] numbers, ref int at, ReadOnlySpan<float> value, int floats)
    {
        for (int index = 0; index < 7; index++)
        {
            numbers[at++] = index < floats && index < value.Length ? Bits(value[index]) : 0;
        }
    }

    public string Instances()
    {
        text.Clear();

        int root = engine.CreateInstance(archetype, NewHandler());
        Line($"root {Ordinal(root)}");

        if (root != SceneEngine.InvalidIndex)
        {
            Exercise(root);
            engine.DestroyInstance(root);
            Line("destroyed");
        }

        engine.ReleaseArchetype(archetype);
        archetype = SceneEngine.InvalidIndex;
        animation.ReleaseScriptSetArchetype(scriptSet);
        scriptSet = null;

        return text.ToString();
    }

    private void Exercise(int root)
    {
        List<int> tree = [root];
        for (int child = engine.GetInstanceChildNext(root, EngineFlags.None, SceneEngine.InvalidIndex); child != SceneEngine.InvalidIndex;
            child = engine.GetInstanceChildNext(root, EngineFlags.None, child))
        {
            tree.Add(child);
        }
        Line($"tree {tree.Count}");

        for (int index = 1; index < tree.Count; index += 2)
        {
            engine.SetInstanceHandler(tree[index], NewHandler());
        }

        engine.SetTransform(root, new Transform(new Matrix3(0, -1, 0, 1, 0, 0, 0, 0, 1), new Vector(10, -20, 30.5f)));

        for (int index = 0; index < tree.Count; index++)
        {
            engine.SetInstanceBoundingSphere(tree[index], (index & 1) != 0 ? EngineFlags.DontRecurse : EngineFlags.None, 1.5f + index,
                new Vector(0.5f * index, -0.25f * index, 1.0f));
            engine.SetUserData(tree[index], index * 7);
        }

        Span<float> state = stackalloc float[7];
        for (int index = 1; index < tree.Count; index++)
        {
            SetState(tree[index], index, state);
        }

        engine.UpdateInstance(root, EngineFlags.None, 0.0f);
        Spheres(tree);

        int last = tree[^1];
        SetState(last, 40, state);
        engine.UpdateInstance(last, EngineFlags.DontRecurse, 0.0f);
        engine.UpdateInstance(root, EngineFlags.UpdateWithoutAncestors | EngineFlags.UpdateComponents, 0.5f);
        Spheres(tree);

        Play(root);
        ConnectAtHardpoints(root);

        Line("final");
        tree.Clear();
        tree.Add(root);
        for (int child = engine.GetInstanceChildNext(root, EngineFlags.None, SceneEngine.InvalidIndex); child != SceneEngine.InvalidIndex;
            child = engine.GetInstanceChildNext(root, EngineFlags.None, child))
        {
            tree.Add(child);
        }
        foreach (int instance in tree)
        {
            DescribeInstance(instance);
        }
    }

    private void SetState(int instance, int index, Span<float> state)
    {
        for (int k = 0; k < state.Length; k++)
        {
            state[k] = 0.25f * (k + 1) + 0.125f * index;
        }
        Line($"setstate {Ordinal(instance)} {(engine.SetJointState(instance, JointStateType.Basic, state) ? 1 : 0)}");
    }

    private void Spheres(List<int> tree)
    {
        foreach (int instance in tree)
        {
            engine.GetInstanceBoundingSphere(instance, EngineFlags.None, out float radius, out Vector center);
            engine.GetInstanceBoundingSphere(instance, EngineFlags.DontRecurse, out float own, out Vector ownCenter);
            Line($"sphere {Ordinal(instance)} {F(radius)} {F(center)} {F(own)} {F(ownCenter)}");
        }
    }

    private void DescribeInstance(int instance)
    {
        PartName part = engine.GetInstancePartName(instance);
        int partArchetype = engine.GetInstanceArchetype(instance);
        string archetypeName = NameOf(partArchetype);
        engine.ReleaseArchetype(partArchetype);

        Span<float> floats = stackalloc float[Transform.FloatCount];
        engine.GetTransform(instance).CopyTo(floats);
        Line($"instance {Ordinal(instance)} part {part.Name} {part.Crc:X8} archetype {archetypeName} parent {Ordinal(engine.GetInstanceParent(instance))} " +
            $"root {Ordinal(engine.GetInstanceRoot(instance))} user {engine.GetUserData(instance)} transform {F(floats)}");

        if (engine.GetJointInfo(instance) is JointInfo info)
        {
            Span<float> joint = stackalloc float[JointInfo.FloatCount];
            info.CopyTo(joint);
            Span<float> state = stackalloc float[7];
            state.Clear();
            engine.GetJointState(instance, JointStateType.Basic, state);
            Line($"joint {(int)info.Type} {F(joint)} state {F(state[..info.StateVectorSize])}");
        }
    }

    private static (uint Flags, float Time, float Scale) StartOf(int index) => index switch
    {
        0 => (AnimationFlags.Loop, AnimationTime.Begin, 1.0f),
        1 => (AnimationFlags.Forward, AnimationTime.Begin, 1.0f),
        2 => (AnimationFlags.Oscillate, AnimationTime.Begin, 1.5f),
        3 => (AnimationFlags.Loop | AnimationFlags.TranslationBlendY, AnimationTime.Begin, 1.0f),
        4 => (AnimationFlags.Backwards | AnimationFlags.Overlay, AnimationTime.End, 1.0f),
        _ => (AnimationFlags.Forward, 0.3f, 1.0f),
    };

    private void Play(int root)
    {
        EventRecorder events = new(this);
        int previous = -1;
        int scripts = engine.IsArchetypeCompound(archetype) ? scriptNames.Count : 0;
        for (int index = 0; index < scripts; index++)
        {
            int script = animation.CreateScriptInstance(scriptSet, root, scriptNames[index], events, 0x1234);
            (uint flags, float time, float scale) = StartOf(index);
            int started = animation.ScriptStart(script, flags, time, scale, index > 0 ? 0.25f : 0.0f);
            bool named = animation.GetInstanceName(script, out string? name);
            bool hasHeight = animation.GetScriptStartHeight(script, out float height);
            int channels = 0;
            animation.EnumerateChannels(_ => ++channels < 1000, script);
            Line($"play {scriptNames[index]} {(script != -1 ? 1 : 0)} {started} {F(animation.GetDuration(script))} {(named ? name : "-")} " +
                $"{(hasHeight ? F(height) : "-")} {channels}");

            for (int step = 0; step < ScriptSteps; step++)
            {
                animation.UpdateInstance(root, StepTime);
                engine.UpdateInstance(root, EngineFlags.None, StepTime);

                switch (step)
                {
                    case 5:
                        animation.ChangeScriptPosition(script, new Vector(1, 2, 3));
                        break;
                    case 7:
                        animation.ChangeScriptOrientation(script, new Matrix3(0, 0, 1, 0, 1, 0, -1, 0, 0));
                        break;
                    case 8:
                        animation.AdjustStartPosition(script, new Vector(0.5f, 0, 0));
                        break;
                    case 9:
                        Find(script);
                        break;
                    case 11:
                        bool offsetFound = animation.GetRootOffset(script, out Vector rootOffset, AnimationFlags.Forward, 0.5f);
                        Line($"rootoffset {(offsetFound ? 1 : 0)} {F(rootOffset)}");
                        break;
                }

                bool rooted = animation.GetRootData(script, out Vector absolute, out Vector offset);
                Line($"step {F(animation.GetCurrentTime(script))} {(animation.ScriptIsDone(script) ? 1 : 0)} {(rooted ? 1 : 0)} {F(absolute)} {F(offset)}");
            }

            if (previous != -1)
            {
                animation.ReleaseScriptInstance(previous);
                animation.UpdateInstance(root, StepTime);
                engine.UpdateInstance(root, EngineFlags.None, StepTime);
            }
            previous = script;
        }

        if (previous != -1)
        {
            animation.ScriptStop(previous);
            animation.ReleaseScriptInstance(previous);
        }

        PlayChannel(root, events);
    }

    private void Find(int script)
    {
        ChannelObject? first = null;
        animation.EnumerateChannels(channel =>
        {
            first = channel;
            return false;
        }, script);

        Target target = animation.GetChannelTarget(first);
        ChannelObject? found = animation.FindChannel(script, target);
        GenResult archetypeFound = animation.GetChannelArchetype(first, out ChannelArchetype? channelArchetype);
        Line($"find {(first != null ? 1 : 0)} {(found == first ? 1 : 0)} {(animation.ScriptContainsChannel(script, first) ? 1 : 0)} " +
            $"{(animation.ChannelInUse(first) ? 1 : 0)} {(int)target.Type} {Ordinal(target.Instance)} {(int)archetypeFound} " +
            $"{(channelArchetype != null ? F(channelArchetype.Duration) : "-")}");
    }

    private void PlayChannel(int root, EventRecorder events)
    {
        Target target = new() { Type = TargetType.Object, Instance = root, EventHandler = events, UserData = 0x1234 };
        ChannelObject? channel = animation.CreateChannelInstance(new VirtualRecorder(this), ChannelArchetype.VectorType | ChannelArchetype.QuaternionType,
            target, root);
        Line($"channel {(channel != null ? 1 : 0)}");
        if (channel == null)
        {
            return;
        }

        bool started = animation.Start(channel, new StartParameters { Flags = AnimationFlags.Loop });
        Line($"cstart {(started ? 1 : 0)}");
        for (int step = 0; step < 5; step++)
        {
            animation.UpdateInstance(root, StepTime);
            engine.UpdateInstance(root, EngineFlags.None, StepTime);
            Line($"cstep {(animation.ChannelInUse(channel) ? 1 : 0)}");
        }

        Line($"cdestroy {(int)animation.DestroyChannelInstance(channel)} {(animation.ChannelInUse(channel) ? 1 : 0)}");
    }

    private void ConnectAtHardpoints(int root)
    {
        int rootArchetype = engine.GetInstanceArchetype(root);
        List<string> labels = [];
        hardpoints.EnumerateHardpoints(labels.Add, rootArchetype);

        if (labels.Count != 0)
        {
            int child = engine.CreateInstance(rootArchetype, NewHandler());
            int result = hardpoints.Connect(root, PartName.Of(labels[0]), child, PartName.Of(labels[^1]));
            Line($"connect {labels[0]} {labels[^1]} {result}");
            if (engine.GetJointInfo(child) is JointInfo info)
            {
                Span<float> joint = stackalloc float[JointInfo.FloatCount];
                info.CopyTo(joint);
                Line($"connected {(int)info.Type} {F(info.Type == JointType.Fixed ? joint[3..15] : joint[..20])}");
            }
            engine.DestroyInstance(child);
        }
        engine.ReleaseArchetype(rootArchetype);
    }

    private RecordingHandler NewHandler() => new(this, handlerCount++);

    private string Ordinal(int instance)
    {
        if (instance == SceneEngine.InvalidIndex)
        {
            return "-";
        }
        if (!ordinals.TryGetValue(instance, out int ordinal))
        {
            ordinal = ordinals.Count;
            ordinals.Add(instance, ordinal);
        }
        return "#" + ordinal;
    }

    private void Line(string line) => text.Append(line).Append('\n');

    private static uint Bits(float value) => BitConverter.SingleToUInt32Bits(value);

    private static string F(float value) => $"{Bits(value):X8}({CNumbers.FormatG(value, 6, 2)})";

    private static string F(in Vector value) => $"{F(value.X)} {F(value.Y)} {F(value.Z)}";

    private static string F(ReadOnlySpan<float> values)
    {
        StringBuilder result = new();
        foreach (float value in values)
        {
            if (result.Length != 0)
            {
                result.Append(' ');
            }
            result.Append(F(value));
        }
        return result.ToString();
    }

    private sealed class RecordingHandler(SceneSweep sweep, int number) : IInstanceHandler
    {
        private Transform transform = Transform.Identity;
        private float radius;
        private Vector radiusCenter;
        private uint flags;

        private void Log(string call, int instance, string arguments = "") =>
            sweep.Line($"H{number} {call} {sweep.Ordinal(instance)}{(arguments.Length != 0 ? " " + arguments : "")}");

        public void InitializeInstance(int instance)
        {
            Log("init", instance);
            transform = Transform.Identity;
            radius = 0.0f;
            radiusCenter = default;
        }

        public void CreateInstance(int instance) => Log("create", instance);

        public void DestroyInstance(int instance) => Log("destroy", instance);

        public void SetPosition(int instance, in Vector position)
        {
            Log("setpos", instance, F(position));
            transform.Translation = position;
        }

        public Vector GetPosition(int instance)
        {
            Log("getpos", instance);
            return transform.Translation;
        }

        public void SetOrientation(int instance, in Matrix3 orientation)
        {
            Span<float> floats = stackalloc float[9];
            orientation.CopyTo(floats);
            Log("setorient", instance, F(floats));
            transform.Orientation = orientation;
        }

        public Matrix3 GetOrientation(int instance)
        {
            Log("getorient", instance);
            return transform.Orientation;
        }

        public void SetTransform(int instance, in Transform value)
        {
            Span<float> floats = stackalloc float[Transform.FloatCount];
            value.CopyTo(floats);
            Log("settrans", instance, F(floats));
            transform = value;
        }

        public Transform GetTransform(int instance)
        {
            Log("gettrans", instance);
            return transform;
        }

        public void GetCenteredRadius(int instance, out float r, out Vector center)
        {
            Log("getradius", instance);
            r = radius;
            center = radiusCenter;
        }

        public void SetCenteredRadius(int instance, float r, in Vector center)
        {
            Log("setradius", instance, $"{F(r)} {F(center)}");
            radius = r;
            radiusCenter = center;
        }

        public void SetInstanceFlags(int instance, uint value)
        {
            Log("setflags", instance, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            flags = value;
        }

        public uint GetInstanceFlags(int instance)
        {
            Log("getflags", instance);
            return flags;
        }

        public bool JointChanged(int instance)
        {
            Log("jointchanged", instance);
            return number % 3 == 0;
        }
    }

    private sealed class VirtualRecorder(SceneSweep sweep) : IVirtualChannel
    {
        public int Update(Span<float> destination, ChannelObject channel, in Target target, float time)
        {
            sweep.Line($"V update {(int)target.Type} {sweep.Ordinal(target.Instance)} {F(time)}");
            destination[0] = time;
            destination[1] = 2.0f * time;
            destination[2] = -time;
            destination[3] = 1.0f;
            destination[4] = 0.25f * time;
            destination[5] = 0.0f;
            destination[6] = 0.5f;
            return 0;
        }
    }

    private sealed class EventRecorder(SceneSweep sweep) : IAnimationEventHandler
    {
        public void OnEvent(ChannelObject channel, nint userData, ReadOnlySpan<AnimationEvent> events)
        {
            StringBuilder line = new($"E event {userData:X} {events.Length}");
            foreach (AnimationEvent animationEvent in events)
            {
                line.Append(' ').Append(F(animationEvent.Time)).Append(' ').Append(animationEvent.EventType);
            }
            sweep.Line(line.ToString());
        }

        public void OnLoop(ChannelObject channel, ref Transform transform, nint userData)
        {
            Span<float> floats = stackalloc float[Transform.FloatCount];
            transform.CopyTo(floats);
            sweep.Line($"E loop {userData:X} {F(floats)}");
        }
    }
}
