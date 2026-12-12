using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.FileSystems;
using Liberty.Rendering.Characters;

namespace Liberty.Rendering.Interop;

public sealed class DeformableSweep
{
    public const int MaximumLevels = 8;

    public const int MaximumScripts = 3;

    public const int ScriptSteps = 8;

    private const float StepTime = 0.1f;

    private readonly SceneEngine _engine = new();
    private readonly DeformableComponent _deformables;
    private readonly AnimationComponent _animation;
    private readonly Dictionary<string, (ScriptSet? Set, List<string> Names)> _scriptSets = [];

    public DeformableSweep()
    {
        _engine.AddComponent("Animation", new AnimationComponent());
        _engine.AddComponent("Hardpoint", new Hardpoints());
        _engine.AddComponent("Deformable", new DeformableComponent(null));
        _deformables = _engine.GetComponent<DeformableComponent>()!;
        _animation = _engine.GetComponent<AnimationComponent>()!;
    }

    public int Skin(string path, string animations, Span<uint> numbers)
    {
        uint[] skinned = Skin(path, animations);
        if (skinned.Length > 0 && skinned.Length <= numbers.Length)
        {
            skinned.CopyTo(numbers);
        }
        return skinned.Length;
    }

    private static float PoseValue(int bone, int index) => 0.25f + 0.05f * index + 0.01f * bone;

    public uint[] Skin(string path, string animations)
    {
        List<uint> numbers = [];

        DeformPartDescription part = new()
        {
            MeshCount = MaximumLevels,
            Meshes = new DeformPartMeshDescription[MaximumLevels],
            FileName = path,
            DynamicLodCount = MaximumLevels,
        };
        for (int level = 0; level < MaximumLevels; level++)
        {
            part.Meshes[level] = new DeformPartMeshDescription();
        }

        DeformableObject? deformable = _deformables.Create([part]);
        numbers.Add(deformable != null ? 1u : 0u);
        if (deformable == null)
        {
            return [.. numbers];
        }

        numbers.Add((uint)part.MeshCount);
        for (int level = 0; level < part.MeshCount; level++)
        {
            numbers.Add(Bits(part.Meshes[level].LodFraction));
        }

        int root = deformable.Root;
        _engine.SetTransform(root, new Transform(new Matrix3(0, 0, 1, 0, 1, 0, -1, 0, 0), new Vector(1, 2, 3)));

        Span<float> state = new float[7];
        int bone = 0;
        for (int child = _engine.GetInstanceChildNext(root, EngineFlags.None, SceneEngine.InvalidIndex); child != SceneEngine.InvalidIndex;
            child = _engine.GetInstanceChildNext(root, EngineFlags.None, child))
        {
            bone++;
            for (int valueIndex = 0; valueIndex < state.Length; valueIndex++)
            {
                state[valueIndex] = PoseValue(bone, valueIndex);
            }
            _engine.SetJointState(child, state);
        }
        numbers.Add((uint)bone);

        _engine.UpdateInstance(root, EngineFlags.None, 0.0f);

        bool sphere = deformable.GetBoundingSphere(out float radius, out Vector center);
        numbers.Add(sphere ? 1u : 0u);
        numbers.Add(Bits(radius));
        numbers.Add(Bits(center.X));
        numbers.Add(Bits(center.Y));
        numbers.Add(Bits(center.Z));

        DeformablePart deformablePart = deformable.Parts[0];
        SkeletonInstance skeleton = deformablePart.Skeleton!;
        numbers.Add((uint)skeleton.NextBone);

        AddVertices(numbers, deformablePart, deformablePart.MeshCount);

        Play(numbers, deformable, root, animations);
        AddVertices(numbers, deformablePart, Math.Min(1, deformablePart.MeshCount));

        _deformables.Destroy(deformable);
        return [.. numbers];
    }

    private static void AddVertices(List<uint> numbers, DeformablePart deformablePart, int levels)
    {
        SkeletonInstance skeleton = deformablePart.Skeleton!;
        for (int level = 0; level < levels; level++)
        {
            DeformableMesh mesh = deformablePart.GetMesh(level);
            bool filled = mesh.FillVertices(skeleton, deformablePart, true);
            numbers.Add((uint)mesh.VertexCount);
            numbers.Add(filled ? 1u : 0u);
            if (filled)
            {
                for (int vertexIndex = 0; vertexIndex < mesh.VertexCount; vertexIndex++)
                {
                    DfmVertex vertex = deformablePart.Vertices[vertexIndex];
                    numbers.Add(Bits(vertex.Position.X));
                    numbers.Add(Bits(vertex.Position.Y));
                    numbers.Add(Bits(vertex.Position.Z));
                    numbers.Add(Bits(vertex.Normal.X));
                    numbers.Add(Bits(vertex.Normal.Y));
                    numbers.Add(Bits(vertex.Normal.Z));
                    numbers.Add(Bits(vertex.U));
                    numbers.Add(Bits(vertex.V));
                }
            }
        }
    }

    private (ScriptSet? Set, List<string> Names) ScriptsOf(string path)
    {
        if (!_scriptSets.TryGetValue(path, out (ScriptSet? Set, List<string> Names) scripts))
        {
            FileSystemFactory.Create(SceneFiles.Describe(path), out FileSystem? files);
            ScriptSet? set = files != null ? _animation.CreateScriptSetArchetype(files) : null;
            files?.Release();
            List<string> names = [];
            _animation.EnumerateScripts(names.Add, set);
            scripts = (set, names);
            _scriptSets.Add(path, scripts);
        }
        return scripts;
    }

    private void AddRoot(List<uint> numbers, int root)
    {
        Span<float> floats = new float[Transform.FloatCount];
        _engine.GetTransform(root).CopyTo(floats);
        foreach (float value in floats)
        {
            numbers.Add(Bits(value));
        }
    }

    private void Step(List<uint> numbers, DeformableObject deformable, int root, int steps)
    {
        for (int step = 0; step < steps; step++)
        {
            _animation.UpdateInstance(root, StepTime);
            _engine.UpdateInstance(root, EngineFlags.None, StepTime);
            deformable.Deform([0], StepTime);
            AddRoot(numbers, root);
        }
    }

    private bool IsSpherical(int bone) => _engine.GetJointInfo(bone) is JointInfo info && info.Type == JointType.Spherical;

    private static (AnimationFlags Flags, float Time, float Heading) StartOf(int index) => index switch
    {
        0 => (AnimationFlags.Loop, 0.0f, -1.0f),
        1 => (AnimationFlags.Forward, 0.25f, -1.0f),
        _ => (AnimationFlags.Forward, 0.0f, 1.0f),
    };

    private void Play(List<uint> numbers, DeformableObject deformable, int root, string animations)
    {
        deformable.SetFloorHeight(0.5f);
        deformable.SetPosition(new Vector(10, 0, -5));
        deformable.SetOrientation(new Matrix3(0, 0, 1, 0, 1, 0, -1, 0, 0));
        AddRoot(numbers, root);

        (ScriptSet? set, List<string> names) = ScriptsOf(animations);
        int first = -1;
        for (int index = 0; index < names.Count && index < MaximumScripts; index++)
        {
            (AnimationFlags flags, float time, float heading) = StartOf(index);
            int instance = deformable.StartMotion(set, names[index], time, index > 0 ? 0.2f : 0.0f, 1.0f, 1.0f, flags, heading);
            if (index == 0)
            {
                first = instance;
            }
            numbers.Add(instance != -1 ? 1u : 0u);
            numbers.Add((uint)deformable.GetActiveScriptCount());
            Step(numbers, deformable, root, ScriptSteps);
        }

        List<int> tree = [];
        for (int child = _engine.GetInstanceChildNext(root, EngineFlags.None, SceneEngine.InvalidIndex); child != SceneEngine.InvalidIndex;
            child = _engine.GetInstanceChildNext(root, EngineFlags.None, child))
        {
            tree.Add(child);
        }
        numbers.Add((uint)tree.Count);
        int end = tree.Find(bone => _engine.GetInstancePartName(bone).Name is string name &&
            (name.Equals("Body_Head", StringComparison.OrdinalIgnoreCase) || name.Equals("Head", StringComparison.OrdinalIgnoreCase)));
        if (!tree.Exists(bone => bone == end) || !IsSpherical(end) || !IsSpherical(_engine.GetInstanceParent(end)))
        {
            end = SceneEngine.InvalidIndex;
        }
        numbers.Add(end != SceneEngine.InvalidIndex ? 1u : 0u);
        if (end != SceneEngine.InvalidIndex)
        {
            int parent = _engine.GetInstanceParent(end);
            int grandparent = _engine.GetInstanceParent(parent);

            AimDescription chain = new()
            {
                Root = grandparent,
                EndEffector = end,
                Flags = AimFlags.EndEffectorPosition | AimFlags.EndEffectorOrientation,
                Target = () => new Vector(0.5f, 1.5f, 0.3f),
                Orientation = () => Matrix3.Identity,
            };
            ScriptLink? aim = deformable.StartAim(chain, 0.2f);
            numbers.Add(aim != null ? 1u : 0u);
            Step(numbers, deformable, root, 5);
            deformable.EndAim(aim);
            Step(numbers, deformable, root, 3);

            AimDescription single = new()
            {
                Root = parent,
                EndEffector = end,
                Flags = AimFlags.Point | AimFlags.AimK,
                Target = () => new Vector(2, 1, 0),
                Orientation = () => Matrix3.Identity,
            };
            aim = deformable.StartAim(single, 0.0f);
            numbers.Add(aim != null ? 1u : 0u);
            Step(numbers, deformable, root, 3);
            deformable.EndAim(aim);
            Step(numbers, deformable, root, 2);
            numbers.Add((uint)deformable.GetActiveScriptCount());
        }

        deformable.StopSingleMotion(first);
        numbers.Add((uint)deformable.GetActiveScriptCount());
        deformable.StopMotion();
        numbers.Add((uint)deformable.GetActiveScriptCount());
    }

    private static uint Bits(float value) => BitConverter.SingleToUInt32Bits(value);
}
