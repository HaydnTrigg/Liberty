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

    private readonly SceneEngine _engine = new();
    private readonly Hardpoints _hardpoints;
    private readonly AnimationComponent _animation;
    private readonly StringBuilder _text = new();
    private readonly Dictionary<int, int> _ordinals = [];
    private readonly List<string> _scriptNames = [];
    private ScriptSet? _scriptSet;
    private int _archetype = SceneEngine.InvalidIndex;
    private int _handlerCount;

    public SceneSweep()
    {
        _engine.AddComponent("Animation", new AnimationComponent());
        _engine.AddComponent("Hardpoint", new Hardpoints());
        _hardpoints = _engine.GetComponent<Hardpoints>()!;
        _animation = _engine.GetComponent<AnimationComponent>()!;
    }

    public int ScriptCount => _scriptNames.Count;

    public void Load(string path, string name)
    {
        _text.Clear();
        _ordinals.Clear();
        _scriptNames.Clear();
        _handlerCount = 0;

        FileSystemFactory.Create(SceneFiles.Describe(path), out FileSystem? files);
        if (files == null)
        {
            Line("no file");
            return;
        }

        _archetype = _engine.CreateArchetype(PartName.FromName(name), files);
        files.Release();

        DescribeArchetype();

        FileSystemFactory.Create(SceneFiles.Describe(path), out FileSystem? scripts);
        _scriptSet = scripts != null ? _animation.CreateScriptSetArchetype(scripts) : null;
        scripts?.Release();

        Line($"scripts {(_scriptSet != null ? "yes" : "no")}");
        _animation.EnumerateScripts(_scriptNames.Add, _scriptSet);
        foreach (string script in _scriptNames)
        {
            int channels = ChannelsOf(script).Count;
            bool hasHeight = _animation.GetScriptStartHeight(_scriptSet, script, out float height);
            Line($"script {script} duration {Format(_animation.GetDuration(_scriptSet, script))} height {(hasHeight ? Format(height) : "-")} channels {channels}");
        }
    }

    private List<ChannelArchetype> ChannelsOf(string script)
    {
        List<ChannelArchetype> channels = [];
        if (_scriptSet != null && _scriptSet.Scripts.TryGetValue(PartName.FromName(script).Crc, out ScriptArchetype? scriptArchetype))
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

    private string NameOf(int archetypeId) => _engine.GetArchetype(archetypeId)?.Name ?? "";

    private void DescribeArchetype()
    {
        Line($"archetype {(_archetype != SceneEngine.InvalidIndex ? "yes" : "no")} compound {(_engine.IsArchetypeCompound(_archetype) ? 1 : 0)}");

        List<int> parts = [];
        _engine.EnumerateArchetypeParts(_archetype, (_, part) =>
        {
            parts.Add(part);
            return true;
        });

        foreach (int part in parts)
        {
            EngineArchetype partArchetype = _engine.GetArchetype(part)!;
            Line($"part {_engine.GetArchetypePartName(_archetype, part)} file {partArchetype.Name} {partArchetype.Crc:X8}");
        }

        Span<float> floats = new float[JointInfo.FloatCount];
        foreach (ArchetypeJoint joint in _engine.GetArchetype(_archetype)?.Joints ?? [])
        {
            joint.Info.CopyTo(floats);
            Line($"joint {joint.Parent.Archetype!.Name} {joint.Child.Archetype!.Name} {(int)joint.Info.Type} {Format(floats)}");
        }

        List<int> simple = parts.Count == 0 ? [_archetype] : parts;
        foreach (int part in simple)
        {
            DescribeHardpoints(part);
        }
    }

    private void DescribeHardpoints(int part)
    {
        List<string> labels = [];
        _hardpoints.EnumerateHardpoints(labels.Add, part);
        Line($"hardpoints {NameOf(part)} {labels.Count}");

        Span<float> floats = new float[17];
        foreach (string label in labels)
        {
            PartName name = PartName.FromName(label);
            bool found = _hardpoints.RetrieveHardpointInfo(part, name, out HardpointInfo info);
            info.Point.CopyTo(floats);
            info.Orientation.CopyTo(floats[3..]);
            info.Axis.CopyTo(floats[12..]);
            floats[15] = info.Min;
            floats[16] = info.Max;
            Line($"hp {label} {(found ? 1 : 0)} {(int)info.Type} {Format(floats)}");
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
        List<ChannelArchetype> channels = (uint)script < (uint)_scriptNames.Count ? ChannelsOf(_scriptNames[script]) : [];

        uint[] numbers = new uint[channels.Count * ChannelNumbers];
        int offset = 0;
        Span<AnimationEvent> events = new AnimationEvent[ChannelObject.EventBufferSize];
        foreach (ChannelArchetype channel in channels)
        {
            int floats = ChannelArchetype.GetFrameSize(channel.DataType) / 4;
            numbers[offset++] = channel.DataType;
            numbers[offset++] = Bits(channel.Duration);
            for (int end = 0; end < 2; end++)
            {
                numbers[offset++] = (uint)channel.GetDataAtExtreme(end != 0, out ReadOnlySpan<float> value);
                Put(numbers, ref offset, value, floats);
            }

            float previous = 0.0f;
            for (int sampleIndex = 0; sampleIndex < SampleCount; sampleIndex++)
            {
                float time = channel.Duration * sampleIndex / 63.0f;

                numbers[offset++] = (uint)channel.GetDataPair(time, out ReadOnlySpan<float> baseValue, out ReadOnlySpan<float> nextValue, out float ratio);
                numbers[offset++] = Bits(ratio);
                Put(numbers, ref offset, baseValue, floats);
                Put(numbers, ref offset, nextValue, floats);

                numbers[offset++] = (uint)channel.GetTimedDataPair(time, out _, out _, out float baseTime, out float nextTime, out ratio);
                numbers[offset++] = Bits(baseTime);
                numbers[offset++] = Bits(nextTime);
                numbers[offset++] = Bits(ratio);

                numbers[offset++] = (uint)channel.GetEvents(previous, time, events, out uint count);
                numbers[offset++] = count;
                numbers[offset++] = (uint)channel.GetEventsAtTime(time, events, out count);
                numbers[offset++] = count;

                previous = time;
            }
        }
        return numbers;
    }

    private static void Put(uint[] numbers, ref int offset, ReadOnlySpan<float> value, int floats)
    {
        for (int index = 0; index < 7; index++)
        {
            numbers[offset++] = index < floats && index < value.Length ? Bits(value[index]) : 0;
        }
    }

    public void Instances()
    {
        _text.Clear();

        int root = _engine.CreateInstance(_archetype, NewHandler());
        Line($"root {Ordinal(root)}");

        if (root != SceneEngine.InvalidIndex)
        {
            Exercise(root);
            _engine.DestroyInstance(root);
            Line("destroyed");
        }

        _engine.ReleaseArchetype(_archetype);
        _archetype = SceneEngine.InvalidIndex;
        _scriptSet = null;
    }

    private void Exercise(int root)
    {
        List<int> tree = [root];
        for (int child = _engine.GetInstanceChildNext(root, EngineFlags.None, SceneEngine.InvalidIndex); child != SceneEngine.InvalidIndex;
            child = _engine.GetInstanceChildNext(root, EngineFlags.None, child))
        {
            tree.Add(child);
        }
        Line($"tree {tree.Count}");

        for (int index = 1; index < tree.Count; index += 2)
        {
            _engine.SetInstanceHandler(tree[index], NewHandler());
        }

        _engine.SetTransform(root, new Transform(new Matrix3(0, -1, 0, 1, 0, 0, 0, 0, 1), new Vector(10, -20, 30.5f)));

        for (int index = 0; index < tree.Count; index++)
        {
            _engine.SetInstanceBoundingSphere(tree[index], (index & 1) != 0 ? EngineFlags.DontRecurse : EngineFlags.None, 1.5f + index,
                new Vector(0.5f * index, -0.25f * index, 1.0f));
            _engine.SetUserData(tree[index], index * 7);
        }

        Span<float> state = new float[7];
        for (int index = 1; index < tree.Count; index++)
        {
            SetState(tree[index], index, state);
        }

        _engine.UpdateInstance(root, EngineFlags.None, 0.0f);
        Spheres(tree);

        int last = tree[^1];
        SetState(last, 40, state);
        _engine.UpdateInstance(last, EngineFlags.DontRecurse, 0.0f);
        _engine.UpdateInstance(root, EngineFlags.UpdateWithoutAncestors | EngineFlags.UpdateComponents, 0.5f);
        Spheres(tree);

        Play(root);
        ConnectAtHardpoints(root);

        Line("final");
        tree.Clear();
        tree.Add(root);
        for (int child = _engine.GetInstanceChildNext(root, EngineFlags.None, SceneEngine.InvalidIndex); child != SceneEngine.InvalidIndex;
            child = _engine.GetInstanceChildNext(root, EngineFlags.None, child))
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
        for (int stateIndex = 0; stateIndex < state.Length; stateIndex++)
        {
            state[stateIndex] = 0.25f * (stateIndex + 1) + 0.125f * index;
        }
        Line($"setstate {Ordinal(instance)} {(_engine.SetJointState(instance, state) ? 1 : 0)}");
    }

    private void Spheres(List<int> tree)
    {
        foreach (int instance in tree)
        {
            _engine.GetInstanceBoundingSphere(instance, EngineFlags.None, out float radius, out Vector center);
            _engine.GetInstanceBoundingSphere(instance, EngineFlags.DontRecurse, out float own, out Vector ownCenter);
            Line($"sphere {Ordinal(instance)} {Format(radius)} {Format(center)} {Format(own)} {Format(ownCenter)}");
        }
    }

    private void DescribeInstance(int instance)
    {
        PartName part = _engine.GetInstancePartName(instance);
        int partArchetype = _engine.GetInstanceArchetype(instance);
        string archetypeName = NameOf(partArchetype);
        _engine.ReleaseArchetype(partArchetype);

        Span<float> floats = new float[Transform.FloatCount];
        _engine.GetTransform(instance).CopyTo(floats);
        Line($"instance {Ordinal(instance)} part {part.Name} {part.Crc:X8} archetype {archetypeName} parent {Ordinal(_engine.GetInstanceParent(instance))} " +
            $"root {Ordinal(_engine.GetInstanceRoot(instance))} user {_engine.GetUserData(instance)} transform {Format(floats)}");

        if (_engine.GetJointInfo(instance) is JointInfo info)
        {
            Span<float> joint = new float[JointInfo.FloatCount];
            info.CopyTo(joint);
            Span<float> state = new float[7];
            state.Clear();
            _engine.GetJointState(instance, state);
            Line($"joint {(int)info.Type} {Format(joint)} state {Format(state[..info.StateVectorSize])}");
        }
    }

    private static (AnimationFlags Flags, float Time, float Scale) StartOf(int index) => index switch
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
        int scripts = _engine.IsArchetypeCompound(_archetype) ? _scriptNames.Count : 0;
        for (int index = 0; index < scripts; index++)
        {
            int script = _animation.CreateScriptInstance(_scriptSet, root, _scriptNames[index], events, 0x1234);
            (AnimationFlags flags, float time, float scale) = StartOf(index);
            int started = _animation.ScriptStart(script, flags, time, scale, index > 0 ? 0.25f : 0.0f);
            bool named = _animation.GetInstanceName(script, out string? name);
            bool hasHeight = _animation.GetScriptStartHeight(script, out float height);
            int channels = 0;
            _animation.EnumerateChannels(_ => ++channels < 1000, script);
            Line($"play {_scriptNames[index]} {(script != -1 ? 1 : 0)} {started} {Format(_animation.GetDuration(script))} {(named ? name : "-")} " +
                $"{(hasHeight ? Format(height) : "-")} {channels}");

            for (int step = 0; step < ScriptSteps; step++)
            {
                _animation.UpdateInstance(root, StepTime);
                _engine.UpdateInstance(root, EngineFlags.None, StepTime);

                switch (step)
                {
                    case 5:
                        _animation.ChangeScriptPosition(script, new Vector(1, 2, 3));
                        break;
                    case 7:
                        _animation.ChangeScriptOrientation(script, new Matrix3(0, 0, 1, 0, 1, 0, -1, 0, 0));
                        break;
                    case 8:
                        _animation.AdjustStartPosition(script, new Vector(0.5f, 0, 0));
                        break;
                    case 9:
                        Find(script);
                        break;
                    case 11:
                        bool offsetFound = _animation.GetRootOffset(script, out Vector rootOffset, AnimationFlags.Forward, 0.5f);
                        Line($"rootoffset {(offsetFound ? 1 : 0)} {Format(rootOffset)}");
                        break;
                }

                bool rooted = _animation.GetRootData(script, out Vector absolute, out Vector offset);
                Line($"step {Format(_animation.GetCurrentTime(script))} {(_animation.ScriptIsDone(script) ? 1 : 0)} {(rooted ? 1 : 0)} {Format(absolute)} {Format(offset)}");
            }

            if (previous != -1)
            {
                _animation.ReleaseScriptInstance(previous);
                _animation.UpdateInstance(root, StepTime);
                _engine.UpdateInstance(root, EngineFlags.None, StepTime);
            }
            previous = script;
        }

        if (previous != -1)
        {
            _animation.ScriptStop(previous);
            _animation.ReleaseScriptInstance(previous);
        }

        PlayChannel(root, events);
    }

    private void Find(int script)
    {
        ChannelObject? first = null;
        _animation.EnumerateChannels(channel =>
        {
            first = channel;
            return false;
        }, script);

        Target target = _animation.GetChannelTarget(first);
        ChannelObject? found = _animation.FindChannel(script, target);
        GeneralResult archetypeFound = _animation.GetChannelArchetype(first, out ChannelArchetype? channelArchetype);
        Line($"find {(first != null ? 1 : 0)} {(found == first ? 1 : 0)} {(_animation.ScriptContainsChannel(script, first) ? 1 : 0)} " +
            $"{(_animation.ChannelInUse(first) ? 1 : 0)} {(int)target.Type} {Ordinal(target.Instance)} {(int)archetypeFound} " +
            $"{(channelArchetype != null ? Format(channelArchetype.Duration) : "-")}");
    }

    private void PlayChannel(int root, EventRecorder events)
    {
        Target target = new() { Type = TargetType.Object, Instance = root, EventHandler = events, UserData = 0x1234 };
        ChannelObject? channel = _animation.CreateChannelInstance(new VirtualRecorder(this), ChannelArchetype.VectorType | ChannelArchetype.QuaternionType,
            target, root);
        Line($"channel {(channel != null ? 1 : 0)}");
        if (channel == null)
        {
            return;
        }

        bool started = _animation.Start(channel, new StartParameters { Flags = AnimationFlags.Loop });
        Line($"cstart {(started ? 1 : 0)}");
        for (int step = 0; step < 5; step++)
        {
            _animation.UpdateInstance(root, StepTime);
            _engine.UpdateInstance(root, EngineFlags.None, StepTime);
            Line($"cstep {(_animation.ChannelInUse(channel) ? 1 : 0)}");
        }

        Line($"cdestroy {(int)_animation.DestroyChannelInstance(channel)} {(_animation.ChannelInUse(channel) ? 1 : 0)}");
    }

    private void ConnectAtHardpoints(int root)
    {
        int rootArchetype = _engine.GetInstanceArchetype(root);
        List<string> labels = [];
        _hardpoints.EnumerateHardpoints(labels.Add, rootArchetype);

        if (labels.Count != 0)
        {
            int child = _engine.CreateInstance(rootArchetype, NewHandler());
            int result = _hardpoints.Connect(root, PartName.FromName(labels[0]), child, PartName.FromName(labels[^1]));
            Line($"connect {labels[0]} {labels[^1]} {result}");
            if (_engine.GetJointInfo(child) is JointInfo info)
            {
                Span<float> joint = new float[JointInfo.FloatCount];
                info.CopyTo(joint);
                Line($"connected {(int)info.Type} {Format(info.Type == JointType.Fixed ? joint[3..15] : joint[..20])}");
            }
            _engine.DestroyInstance(child);
        }
        _engine.ReleaseArchetype(rootArchetype);
    }

    private RecordingHandler NewHandler() => new(this, _handlerCount++);

    private string Ordinal(int instance)
    {
        if (instance == SceneEngine.InvalidIndex)
        {
            return "-";
        }
        if (!_ordinals.TryGetValue(instance, out int ordinal))
        {
            ordinal = _ordinals.Count;
            _ordinals.Add(instance, ordinal);
        }
        return "#" + ordinal;
    }

    private void Line(string line) => _text.Append(line).Append('\n');

    private static uint Bits(float value) => BitConverter.SingleToUInt32Bits(value);

    private static string Format(float value) => $"{Bits(value):X8}({Numbers.FormatG(value, 6, 2)})";

    private static string Format(in Vector value) => $"{Format(value.X)} {Format(value.Y)} {Format(value.Z)}";

    private static string Format(ReadOnlySpan<float> values)
    {
        StringBuilder result = new();
        foreach (float value in values)
        {
            if (result.Length != 0)
            {
                result.Append(' ');
            }
            result.Append(Format(value));
        }
        return result.ToString();
    }

    private sealed class RecordingHandler(SceneSweep sweep, int number) : IInstanceHandler
    {
        private Transform _transform = Transform.Identity;
        private float _radius;
        private Vector _radiusCenter;
        private uint _flags;

        private void Log(string call, int instance, string arguments = "") =>
            sweep.Line($"H{number} {call} {sweep.Ordinal(instance)}{(arguments.Length != 0 ? " " + arguments : "")}");

        public void InitializeInstance(int instance)
        {
            Log("init", instance);
            _transform = Transform.Identity;
            _radius = 0.0f;
            _radiusCenter = default;
        }

        public void CreateInstance(int instance) => Log("create", instance);

        public void DestroyInstance(int instance) => Log("destroy", instance);

        public void SetPosition(int instance, in Vector position)
        {
            Log("setpos", instance, Format(position));
            _transform.Translation = position;
        }

        public Vector GetPosition(int instance)
        {
            Log("getpos", instance);
            return _transform.Translation;
        }

        public void SetOrientation(int instance, in Matrix3 orientation)
        {
            Span<float> floats = new float[9];
            orientation.CopyTo(floats);
            Log("setorient", instance, Format(floats));
            _transform.Orientation = orientation;
        }

        public Matrix3 GetOrientation(int instance)
        {
            Log("getorient", instance);
            return _transform.Orientation;
        }

        public void SetTransform(int instance, in Transform transform)
        {
            Span<float> floats = new float[Transform.FloatCount];
            transform.CopyTo(floats);
            Log("settrans", instance, Format(floats));
            _transform = transform;
        }

        public Transform GetTransform(int instance)
        {
            Log("gettrans", instance);
            return _transform;
        }

        public void GetCenteredRadius(int instance, out float radius, out Vector center)
        {
            Log("getradius", instance);
            radius = _radius;
            center = _radiusCenter;
        }

        public void SetCenteredRadius(int instance, float radius, in Vector center)
        {
            Log("setradius", instance, $"{Format(radius)} {Format(center)}");
            _radius = radius;
            _radiusCenter = center;
        }

        public void SetInstanceFlags(int instance, uint flags)
        {
            Log("setflags", instance, flags.ToString(System.Globalization.CultureInfo.InvariantCulture));
            _flags = flags;
        }

        public uint GetInstanceFlags(int instance)
        {
            Log("getflags", instance);
            return _flags;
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
            sweep.Line($"V update {(int)target.Type} {sweep.Ordinal(target.Instance)} {Format(time)}");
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
        public void OnEvent(nint userData, ReadOnlySpan<AnimationEvent> events)
        {
            StringBuilder line = new($"E event {userData:X} {events.Length}");
            foreach (AnimationEvent animationEvent in events)
            {
                line.Append(' ').Append(Format(animationEvent.Time)).Append(' ').Append(animationEvent.EventType);
            }
            sweep.Line(line.ToString());
        }

        public void OnLoop(ChannelObject channel, ref Transform transform, nint userData)
        {
            Span<float> floats = new float[Transform.FloatCount];
            transform.CopyTo(floats);
            sweep.Line($"E loop {userData:X} {Format(floats)}");
        }
    }
}
