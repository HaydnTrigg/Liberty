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

    private readonly SceneEngine engine = new();
    private readonly DeformableComponent deformables;
    private readonly AnimationComponent animation;
    private readonly Dictionary<string, (ScriptSet? Set, List<string> Names)> scriptSets = [];

    public DeformableSweep()
    {
        engine.AddComponent("Animation", new AnimationComponent());
        engine.AddComponent("Hardpoint", new Hardpoints());
        engine.AddComponent("Deformable", new DeformableComponent(null));
        deformables = engine.GetComponent<DeformableComponent>()!;
        animation = engine.GetComponent<AnimationComponent>()!;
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

        DeformPartDesc part = new()
        {
            NumMeshes = MaximumLevels,
            Meshes = new DeformPartMeshDesc[MaximumLevels],
            FileName = path,
            NumDynamicLods = MaximumLevels,
        };
        for (int i = 0; i < MaximumLevels; i++)
        {
            part.Meshes[i] = new DeformPartMeshDesc();
        }

        DeformableObject? deformable = deformables.Create([part]);
        numbers.Add(deformable != null ? 1u : 0u);
        if (deformable == null)
        {
            return [.. numbers];
        }

        numbers.Add((uint)part.NumMeshes);
        for (int i = 0; i < part.NumMeshes; i++)
        {
            numbers.Add(Bits(part.Meshes[i].LodFraction));
        }

        int root = deformable.Root;
        engine.SetTransform(root, new Transform(new Matrix3(0, 0, 1, 0, 1, 0, -1, 0, 0), new Vector(1, 2, 3)));

        Span<float> state = stackalloc float[7];
        int bone = 0;
        for (int child = engine.GetInstanceChildNext(root, EngineFlags.None, SceneEngine.InvalidIndex); child != SceneEngine.InvalidIndex;
            child = engine.GetInstanceChildNext(root, EngineFlags.None, child))
        {
            bone++;
            for (int k = 0; k < state.Length; k++)
            {
                state[k] = PoseValue(bone, k);
            }
            engine.SetJointState(child, JointStateType.Basic, state);
        }
        numbers.Add((uint)bone);

        engine.UpdateInstance(root, EngineFlags.None, 0.0f);

        bool sphere = deformable.GetBoundingSphere(out float radius, out Vector center);
        numbers.Add(sphere ? 1u : 0u);
        numbers.Add(Bits(radius));
        numbers.Add(Bits(center.X));
        numbers.Add(Bits(center.Y));
        numbers.Add(Bits(center.Z));

        DeformablePart deformablePart = deformable.Parts[0];
        SkeletonInstance skeleton = deformablePart.Skeleton!;
        numbers.Add((uint)skeleton.NextBone);

        AddVertices(numbers, deformablePart, deformablePart.NumMeshes);

        Play(numbers, deformable, root, animations);
        AddVertices(numbers, deformablePart, Math.Min(1, deformablePart.NumMeshes));

        deformables.Destroy(deformable);
        return [.. numbers];
    }

    private static void AddVertices(List<uint> numbers, DeformablePart deformablePart, int levels)
    {
        SkeletonInstance skeleton = deformablePart.Skeleton!;
        for (int level = 0; level < levels; level++)
        {
            DeformableMesh mesh = deformablePart.GetMesh(level);
            bool filled = mesh.FillVertices(skeleton, deformablePart, true);
            numbers.Add((uint)mesh.NumVertices);
            numbers.Add(filled ? 1u : 0u);
            if (filled)
            {
                for (int v = 0; v < mesh.NumVertices; v++)
                {
                    DfmVertex vertex = deformablePart.Vertices[v];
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
        if (!scriptSets.TryGetValue(path, out (ScriptSet? Set, List<string> Names) scripts))
        {
            FileSystemFactory.Create(SceneFiles.Describe(path), out FileSystem? files);
            ScriptSet? set = files != null ? animation.CreateScriptSetArchetype(files) : null;
            files?.Release();
            List<string> names = [];
            animation.EnumerateScripts(names.Add, set);
            scripts = (set, names);
            scriptSets.Add(path, scripts);
        }
        return scripts;
    }

    private void AddRoot(List<uint> numbers, int root)
    {
        Span<float> floats = stackalloc float[Transform.FloatCount];
        engine.GetTransform(root).CopyTo(floats);
        foreach (float value in floats)
        {
            numbers.Add(Bits(value));
        }
    }

    private void Step(List<uint> numbers, DeformableObject deformable, int root, int steps)
    {
        for (int step = 0; step < steps; step++)
        {
            animation.UpdateInstance(root, StepTime);
            engine.UpdateInstance(root, EngineFlags.None, StepTime);
            deformable.Deform([0], StepTime);
            AddRoot(numbers, root);
        }
    }

    private bool IsSpherical(int bone) => engine.GetJointInfo(bone) is JointInfo info && info.Type == JointType.Spherical;

    private static (uint Flags, float Time, float Heading) StartOf(int index) => index switch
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
            (uint flags, float time, float heading) = StartOf(index);
            int instance = deformable.StartMotion(set, names[index], time, index > 0 ? 0.2f : 0.0f, 1.0f, 1.0f, flags, heading);
            if (index == 0)
            {
                first = instance;
            }
            numbers.Add(instance != -1 ? 1u : 0u);
            numbers.Add((uint)deformable.GetNumActiveScripts());
            Step(numbers, deformable, root, ScriptSteps);
        }

        List<int> tree = [];
        for (int child = engine.GetInstanceChildNext(root, EngineFlags.None, SceneEngine.InvalidIndex); child != SceneEngine.InvalidIndex;
            child = engine.GetInstanceChildNext(root, EngineFlags.None, child))
        {
            tree.Add(child);
        }
        numbers.Add((uint)tree.Count);
        int end = tree.Find(bone => engine.GetInstancePartName(bone).Name is string name &&
            (name.Equals("Body_Head", StringComparison.OrdinalIgnoreCase) || name.Equals("Head", StringComparison.OrdinalIgnoreCase)));
        if (!tree.Exists(bone => bone == end) || !IsSpherical(end) || !IsSpherical(engine.GetInstanceParent(end)))
        {
            end = SceneEngine.InvalidIndex;
        }
        numbers.Add(end != SceneEngine.InvalidIndex ? 1u : 0u);
        if (end != SceneEngine.InvalidIndex)
        {
            int parent = engine.GetInstanceParent(end);
            int grandparent = engine.GetInstanceParent(parent);

            AimDesc chain = new()
            {
                Name = "chain",
                Root = grandparent,
                EndEffector = end,
                Flags = AimDesc.EndEffectorPosition | AimDesc.EndEffectorOrientation,
                Target = () => new Vector(0.5f, 1.5f, 0.3f),
                Orientation = () => Matrix3.Identity,
            };
            ScriptLink? aim = deformable.StartAim(chain, 0.2f);
            numbers.Add(aim != null ? 1u : 0u);
            Step(numbers, deformable, root, 5);
            deformable.EndAim(aim);
            Step(numbers, deformable, root, 3);

            AimDesc single = new()
            {
                Name = "single",
                Root = parent,
                EndEffector = end,
                Flags = AimDesc.Point | AimDesc.AimK,
                Target = () => new Vector(2, 1, 0),
                Orientation = () => Matrix3.Identity,
            };
            aim = deformable.StartAim(single, 0.0f);
            numbers.Add(aim != null ? 1u : 0u);
            Step(numbers, deformable, root, 3);
            deformable.EndAim(aim);
            Step(numbers, deformable, root, 2);
            numbers.Add((uint)deformable.GetNumActiveScripts());
        }

        deformable.StopSingleMotion(first);
        numbers.Add((uint)deformable.GetNumActiveScripts());
        deformable.StopMotion();
        numbers.Add((uint)deformable.GetNumActiveScripts());
    }

    private static uint Bits(float value) => BitConverter.SingleToUInt32Bits(value);
}
