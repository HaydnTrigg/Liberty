using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files;
using Liberty.Files.Utf;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Characters;

public sealed class DeformableObject : IAnimationEventHandler
{
    private const int MaximumPartMeshes = 8;

    private readonly DeformableComponent _component;
    private readonly SceneEngine _engine;
    private readonly AnimationComponent _animation;
    private readonly List<ScriptLink> _activeScripts = [];
    private DeformablePart[] _parts = [];
    private float _lastHeight;
    private float _deformTimer;

    internal DeformableObject(DeformableComponent component, SceneEngine engine, AnimationComponent animation)
    {
        _component = component;
        _engine = engine;
        _animation = animation;

        _deformTimer = component.DeformPeriod > 0 ? Random.Shared.NextSingle() * component.DeformPeriod : component.DeformPeriod;
    }

    public IReadOnlyList<DeformablePart> Parts => _parts;

    public float FloorHeight { get; private set; }

    public EngineInstance? Root => _parts.Length == 0 || !_parts[0].HasSkeleton ? null : _parts[0].Skeleton.Root;

    private Transform RootTransform => _parts[0].Skeleton.Bones[0].Transform;

    private static Quaternion GetHeadingQuaternion(in Matrix3 orientation)
    {
        Vector heading = orientation.GetK();
        float angle = (float)Math.Atan2(heading.X, heading.Z);
        return new Quaternion(new Vector(0, 1, 0), angle);
    }

    private static int ReadFractions(UtfEntry levels, float[] fractions)
    {
        if (levels.File("Fractions") is not UtfEntry fractionsFile)
        {
            return 0;
        }

        int fractionCount = (int)Math.Min((uint)fractions.Length, fractionsFile.Size / sizeof(float));
        fractionsFile.Read(MemoryMarshal.AsBytes(fractions.AsSpan(0, fractionCount)));
        return fractionCount;
    }

    internal bool Create(DeformPartDescription[] descriptions)
    {
        _parts = new DeformablePart[descriptions.Length];
        for (int partIndex = 0; partIndex < _parts.Length; partIndex++)
        {
            _parts[partIndex] = new DeformablePart(_component);
        }

        for (int partIndex = 0; partIndex < _parts.Length; partIndex++)
        {
            DeformPartDescription description = descriptions[partIndex];

            string? name = description.FileName;
            if (name == null)
            {
                if (description.Meshes.Length == 0 || description.Meshes[0].MeshName is not string meshName)
                {
                    return false;
                }
                name = meshName;
            }

            using UtfArchive? archive = DataFolder.OpenArchive(name);
            if (archive == null || !CreatePart(_parts[partIndex], description, name, archive.Root))
            {
                return false;
            }
        }

        Hardpoints hardpoints = _engine.Hardpoints;
        Dictionary<uint, (EngineInstance? First, EngineInstance? Second)> pairs = [];
        EnumerateHardpoints((bone, hardpoint) =>
        {
            uint crc = PartName.FromName(hardpoint).Crc;
            (EngineInstance? first, EngineInstance? second) = pairs.TryGetValue(crc, out (EngineInstance?, EngineInstance?) pair) ? pair : (null, null);
            if (first == null)
            {
                first = bone;
            }
            else
            {
                second = bone;
                if (hardpoints.Connect(first, PartName.FromName(hardpoint), second, PartName.FromName(hardpoint)) != HardpointConnectResult.Ok)
                {
                    Log.Error($"Deformable: create: cannot connect parts {hardpoint}<->{hardpoint}");
                }
            }
            pairs[crc] = (first, second);
        });

        foreach (DeformablePart part in _parts)
        {
            SkeletonInstance skeleton = part.Skeleton;
            for (int boneIndex = 1; boneIndex < skeleton.NextBone; boneIndex++)
            {
                BoneInstance bone = skeleton.Bones[boneIndex];
                if (bone.Instance?.Parent == null)
                {
                    bone.Instance?.Destroy();
                    bone.Instance = null;
                }
            }
        }
        return true;
    }

    private bool CreatePart(DeformablePart part, DeformPartDescription description, string name, UtfEntry root)
    {
        int slash = name.LastIndexOf('\\');
        string fileName = slash >= 0 ? name[(slash + 1)..] : name;
        int dot = fileName.IndexOf('.');
        string baseName = dot >= 0 ? fileName[..dot] : fileName;

        SkeletonArchetype skeletonArchetype = new(_engine);
        if (!skeletonArchetype.Load("skel_" + baseName, root))
        {
            Log.Warning("couldnt load skeleton");
            skeletonArchetype.Release();
            return false;
        }

        SkeletonInstance skeleton = new(_engine, _component, skeletonArchetype);

        float[] fractions = new float[MaximumPartMeshes];
        Array.Fill(fractions, 1.0f);

        UtfEntry? levels = root.Directory("MultiLevel");
        int lodCount = levels is UtfEntry multiLevel ? ReadFractions(multiLevel, fractions) : 1;
        if (lodCount > description.MeshCount)
        {
            lodCount = description.MeshCount;
        }

        List<DeformableMesh> meshes = [];

        if (lodCount <= 0)
        {
            Log.Warning("no meshes found");
        }
        else
        {
            UtfEntry[] found = [.. (levels ?? root).Children.Where(entry => entry.Name.StartsWith("Mesh", StringComparison.OrdinalIgnoreCase))];
            for (uint level = 0; level < found.Length; level++)
            {
                if (level == 0)
                {
                    if (description.SkipFirstLod)
                    {
                        continue;
                    }
                }
                else if (description.SkipHighLods)
                {
                    break;
                }

                if (found[level].OpenDirectory() is UtfEntry meshFile)
                {
                    string meshName = baseName + (char)('0' + level);
                    bool dynamic = level < description.DynamicLodCount;

                    DeformableMesh? mesh = _component.CreateMesh(skeleton, meshFile, meshName, dynamic);
                    if (mesh != null)
                    {
                        description.Meshes[meshes.Count].LodFraction = fractions[level < MaximumPartMeshes ? level : MaximumPartMeshes - 1];
                        meshes.Add(mesh);
                        if (meshes.Count >= lodCount)
                        {
                            break;
                        }
                    }
                }
            }
        }

        description.MeshCount = meshes.Count;

        if (!part.Create(skeleton, [.. meshes]))
        {
            Log.Warning("warning: couldnt create part.");
        }
        return true;
    }

    internal void Destroy()
    {
        foreach (ScriptLink link in _activeScripts)
        {
            link.Release(_animation);
        }
        _activeScripts.Clear();

        if (_parts.Length != 0)
        {
            EngineInstance? root = Root;

            List<EngineInstance> loose = [];
            foreach (DeformablePart part in _parts)
            {
                if (part.HasSkeleton)
                {
                    part.Skeleton.GetLooseInstances(loose);
                }
            }

            if (root != null)
            {
                root?.Destroy();
            }

            foreach (EngineInstance instance in loose)
            {
                if (instance != root)
                {
                    instance?.Destroy();
                }
            }

            for (int partIndex = _parts.Length - 1; partIndex >= 0; partIndex--)
            {
                _parts[partIndex].Destroy();
            }
            _parts = [];
        }
    }

    public void Deform(ReadOnlySpan<int> meshIndices, float seconds)
    {
        bool changed = false;
        for (int partIndex = 0; partIndex < _parts.Length; partIndex++)
        {
            changed |= _parts[partIndex].SetMesh(meshIndices[partIndex]);
        }

        if (changed)
        {
            _deformTimer = -1.0f;
        }

        _deformTimer -= seconds;
        if (_deformTimer <= 0)
        {
            _deformTimer = _component.DeformPeriod;
            foreach (DeformablePart part in _parts)
            {
                part.Deform();
            }
        }
    }

    private static Visibility CombineVisibility(Visibility first, Visibility second)
    {
        if (first != second)
        {
            if (first < second)
            {
                first = second;
            }
            if (first >= Visibility.PartiallyVisible)
            {
                first = Visibility.PartiallyVisible;
            }
        }
        return first;
    }

    public void Render(IRenderCamera camera, MaterialBase? material)
    {
        Visibility visibility = Visibility.Undetermined;

        float radius = 0;
        Vector center = new(0, 0, 0);

        for (int partIndex = 0; partIndex < _parts.Length; partIndex++)
        {
            if (_parts[partIndex].GetBoundingSphere(out float partRadius, out Vector partCenter))
            {
                radius = partRadius;
                center = partCenter;
            }

            Vector viewPosition = camera.InverseTransform * center;
            Visibility partVisibility = camera.ObjectVisibility(viewPosition, radius);
            if (partVisibility > Visibility.SubPixel)
            {
                _parts[partIndex].Render(camera);
            }

            visibility = partIndex == 0 ? partVisibility : CombineVisibility(visibility, partVisibility);
        }

        if (visibility >= Visibility.PartiallyVisible)
        {
            Visibility childVisibility = _component.Renderer.RenderInstance(camera, Root, 1.0f,
                new Meshes.RenderOptions { SkipCulling = true, Lod = Meshes.LodMode.Relative }, null, material);
            visibility = CombineVisibility(visibility, childVisibility);
        }
    }

    public ScriptInstance? StartMotion(ScriptSet? set, string scriptName, float startTime, float transitionDuration, float timeScale = 1.0f,
        float weight = 1.0f, AnimationOptions options = default, float heading = -1.0f)
    {
        ScriptInstance? result = null;

        Update();

        ScriptInstance? instance = set?.CreateInstance(Root, scriptName, this);
        if (instance == null)
        {
            return result;
        }

        Vector position = RootTransform.Translation;

        float scale = 1.0f;

        Vector offset = new(0, 0, 0);
        if (startTime > 0)
        {
            if (instance.GetRootOffset(out Vector rootOffset, options, startTime, timeScale, transitionDuration, weight, scale))
            {
                offset = rootOffset;
                offset.Z = 0;
                offset.X = 0;
            }
            else
            {
                offset = rootOffset;
            }
        }

        float animationHeight = set?.TryGetStartHeight(scriptName, out float scriptStartHeight) == true ? scale * scriptStartHeight : _lastHeight;

        float startHeight = FloorHeight + animationHeight;
        Vector heightPosition = offset + new Vector(position.X, startHeight, position.Z);

        Quaternion headingQuaternion = heading < 0 ? GetHeadingQuaternion(RootTransform.Orientation) : new Quaternion(new Vector(0, 1, 0), heading);

        Transform start = new(new Matrix3(headingQuaternion), heightPosition);

        if (0 <= instance.Start(options, startTime, timeScale, transitionDuration, weight, scale, start))
        {
            _activeScripts.Add(new ScriptLink { Instance = instance });
            result = instance;
        }
        else
        {
            instance.Dispose();
        }
        return result;
    }

    public void StopMotion()
    {
        foreach (ScriptLink link in _activeScripts)
        {
            link.Release(_animation);
        }
        _activeScripts.Clear();
    }

    public void StopSingleMotion(ScriptInstance? instance)
    {
        for (int scriptIndex = 0; scriptIndex < _activeScripts.Count; scriptIndex++)
        {
            ScriptLink link = _activeScripts[scriptIndex];
            if (!link.IsAim && link.Instance == instance)
            {
                link.Release(_animation);
                _activeScripts.RemoveAt(scriptIndex);
                break;
            }
        }
    }

    private void Update()
    {
        for (int scriptIndex = 0; scriptIndex < _activeScripts.Count;)
        {
            ScriptLink link = _activeScripts[scriptIndex];
            bool remove = false;

            if (link.IsAim)
            {
                if (link.Aim.Done && (link.Aim.Channels.Count == 0 || !_animation.ChannelInUse(link.Aim.Channels[0])))
                {
                    link.Release(_animation);
                    remove = true;
                }
            }
            else if (link.Instance?.IsDone == true)
            {
                link.Instance?.Dispose();
                remove = true;
            }

            if (remove)
            {
                _activeScripts.RemoveAt(scriptIndex);
            }
            else
            {
                scriptIndex++;
            }
        }

        if (_activeScripts.Count == 0)
        {
            _lastHeight = RootTransform.Translation.Y - FloorHeight;
        }
    }

    public void SetPosition(in Vector position)
    {
        Update();

        Vector newPosition = position;
        bool changed = false;

        foreach (ScriptLink link in _activeScripts)
        {
            if (link.IsAim)
            {
                continue;
            }

            float animationHeight;
            float heightChange;
            if (link.Instance is ScriptInstance script && script.TryGetStartHeight(out float scriptStartHeight))
            {
                script.GetRootData(out _, out Vector offset);
                heightChange = offset.Y;
                animationHeight = scriptStartHeight;
            }
            else
            {
                animationHeight = _lastHeight;
                heightChange = 0;
            }

            float desiredRelativeHeight = animationHeight + heightChange;
            float desiredHeight = FloorHeight + desiredRelativeHeight;

            Vector adjusted = position;
            adjusted.Y = desiredHeight;
            newPosition = adjusted;

            link.Instance?.ChangePosition(adjusted);
            changed = true;
        }

        if (!changed)
        {
            newPosition.Y = _lastHeight + FloorHeight;
        }

        Root?.Position = newPosition;
    }

    public void SetOrientation(in Matrix3 orientation)
    {
        foreach (ScriptLink link in _activeScripts)
        {
            if (!link.IsAim)
            {
                link.Instance?.ChangeOrientation(orientation);
            }
        }

        Root?.Orientation = orientation;
    }

    public void SetFloorHeight(float height)
    {
        FloorHeight = height;

        Update();

        foreach (ScriptLink link in _activeScripts)
        {
            if (link.IsAim)
            {
                continue;
            }

            float heightChange;
            float currentHeight;
            float animationHeight;
            if (link.Instance is ScriptInstance script && script.TryGetStartHeight(out float scriptStartHeight))
            {
                script.GetRootData(out Vector absolute, out Vector offset);
                currentHeight = absolute.Y;
                heightChange = offset.Y;
                animationHeight = scriptStartHeight;
            }
            else
            {
                animationHeight = _lastHeight;
                heightChange = 0;
                currentHeight = RootTransform.Translation.Y;
            }

            float desiredRelativeHeight = animationHeight + heightChange;
            float desiredHeight = FloorHeight + desiredRelativeHeight;

            float difference = desiredHeight - currentHeight;
            if (Math.Abs(difference) > FloatEpsilon)
            {
                link.Instance?.AdjustStartPosition(new Vector(0, difference, 0));
            }
        }
    }

    private const float FloatEpsilon = 1.192092896e-07f;

    public int GetActiveScriptCount()
    {
        Update();
        return _activeScripts.Count;
    }

    public void EnumerateHardpoints(Action<EngineInstance?, string> callback)
    {
        foreach (DeformablePart part in _parts)
        {
            SkeletonInstance skeleton = part.Skeleton;
            for (int boneIndex = 0; boneIndex < skeleton.NextBone; boneIndex++)
            {
                EngineInstance? bone = skeleton.Bones[boneIndex].Instance;
                foreach (string name in skeleton.Archetype.Bones[boneIndex].Archetype?.HardpointNames ?? [])
                {
                    callback(bone, name);
                }
            }
        }
    }

    public bool GetBoundingSphere(out float radius, out Vector center)
    {
        radius = 0;
        center = default;

        if (_parts.Length == 0)
        {
            return false;
        }

        float enclosingRadius = 0;
        Vector enclosingCenter = new(0, 0, 0);
        bool found = false;

        foreach (DeformablePart part in _parts)
        {
            if (part.GetBoundingSphere(out float partRadius, out Vector partCenter))
            {
                if (!found)
                {
                    enclosingRadius = partRadius;
                    enclosingCenter = partCenter;
                    found = true;
                }
                else
                {
                    partRadius += (partCenter - enclosingCenter).Magnitude();
                    if (partRadius > enclosingRadius)
                    {
                        enclosingRadius = partRadius;
                    }
                }
            }
        }

        bool result = enclosingRadius > 0;
        if (result)
        {
            center = enclosingCenter;
            radius = enclosingRadius;
        }
        return result;
    }

    public ScriptLink? StartAim(AimDescription description, float transitionDuration)
    {
        EngineInstance? root = Root;

        List<EngineInstance> chain = [];
        bool childOffset = false;

        for (EngineInstance? instance = description.EndEffector; instance != description.Root; instance = instance.Parent)
        {
            if (instance?.JointInfo is not JointInfo info)
            {
                Log.Warning("DeformableObject.StartAim: root is not above the end effector -- exiting");
                return null;
            }

            if (info.Type == JointType.Spherical)
            {
                float magnitude = info.ChildPoint.Magnitude();
                childOffset = magnitude > 1e-5;
            }

            chain.Add(instance);
        }

        for (int chainIndex = 0; chainIndex < chain.Count; chainIndex++)
        {
            if (_animation.IsInstanceExcluded(chain[chainIndex]))
            {
                while (chainIndex-- > 0)
                {
                    _animation.IncludeInstance(chain[chainIndex]);
                }

                Log.Warning("DeformableObject.StartAim: instance blocked -- exiting");
                return null;
            }

            _animation.ExcludeInstance(chain[chainIndex]);
        }

        if (chain.Count > IKScriptLink.MaximumJoints)
        {
            Log.Warning($"too many joints specified for ik event. {chain.Count} / {IKScriptLink.MaximumJoints}");

            foreach (EngineInstance joint in chain)
            {
                _animation.IncludeInstance(joint);
            }
            return null;
        }

        chain.Reverse();
        EngineInstance[] joints = [.. chain];

        IKScriptLink aim = new(_animation, description, joints, childOffset);
        ScriptLink link = new() { Aim = aim };
        _activeScripts.Add(link);

        StartParameters parameters = new()
        {
            TransitionDuration = transitionDuration,
            Options = new() { Overlay = description.Overlay },
        };

        Span<float> state = stackalloc float[Pose.FloatCount];
        for (int jointIndex = 0; jointIndex < joints.Length; jointIndex++)
        {
            Target target = new() { Type = TargetType.Joint, Instance = joints[jointIndex] };

            ChannelObject? channel = _animation.CreateChannelInstance(aim, ChannelDataType.Quaternion, target, root);
            aim.Channels.Add(channel);
            _animation.Start(channel, parameters);

            Quaternion.Identity.CopyTo(state);
            joints[jointIndex].GetJointState(state);
            aim.PreferredOrientations[jointIndex] = new Matrix3(Quaternion.From(state));
        }

        return link;
    }

    public void EndAim(ScriptLink? handle)
    {
        if (handle == null || !_activeScripts.Contains(handle) || handle.Aim is not IKScriptLink aim)
        {
            return;
        }

        aim.Done = true;

        for (EngineInstance? instance = aim.EndEffector; instance != aim.Root && instance != null; instance = instance.Parent)
        {
            _animation.IncludeInstance(instance);
        }
    }

    private ScriptLink? FindScript(ChannelObject channel)
    {
        foreach (ScriptLink link in _activeScripts)
        {
            if (!link.IsAim && link.Instance?.ContainsChannel(channel) == true)
            {
                return link;
            }
        }
        return null;
    }

    void IAnimationEventHandler.OnLoop(ChannelObject channel, ref Transform transform)
    {
        if (FindScript(channel) is not ScriptLink link)
        {
            return;
        }

        Vector position = transform.Translation;

        float animationHeight = link.Instance is ScriptInstance script && script.TryGetStartHeight(out float scriptStartHeight) ? scriptStartHeight : _lastHeight;

        float height = FloorHeight + animationHeight;

        transform.Translation = new Vector(position.X, height, position.Z);
        transform.Orientation = new Matrix3(GetHeadingQuaternion(transform.Orientation));
    }
}
