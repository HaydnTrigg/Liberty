using System;
using System.Collections.Generic;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.FileSystems;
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

    public int Root => _parts.Length == 0 || _parts[0].Skeleton == null ? SceneEngine.InvalidIndex : _parts[0].Skeleton!.Root;

    private Transform RootTransform => _parts[0].Skeleton!.Bones[0].Transform;

    private static Quaternion GetHeadingQuaternion(in Matrix3 orientation)
    {
        Vector heading = orientation.GetK();
        float angle = (float)Math.Atan2(heading.X, heading.Z);
        return new Quaternion(new Vector(0, 1, 0), angle);
    }

    private static int ReadFractions(FileSystem file, float[] fractions)
    {
        nint handle = file.OpenChild(SceneFiles.Describe("Fractions"));
        if (handle == FileSystem.InvalidHandle)
        {
            return 0;
        }

        uint count = file.GetSize(handle, out _) / sizeof(float);
        int fractionCount = (int)Math.Min((uint)fractions.Length, count);

        byte[] bytes = new byte[fractionCount * sizeof(float)];
        file.Read(handle, bytes, out uint read);
        Buffer.BlockCopy(bytes, 0, fractions, 0, (int)Math.Min(read, (uint)bytes.Length) / sizeof(float) * sizeof(float));
        file.CloseHandle(handle);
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
            FileSystem? parent = null;

            if (name == null)
            {
                if (description.Meshes.Length == 0 || description.Meshes[0].MeshName == null)
                {
                    return false;
                }
                name = description.Meshes[0].MeshName!;
                parent = description.Meshes[0].MeshParent;
            }

            FileSystem? file;
            GeneralResult opened = parent != null
                ? parent.CreateInstance(SceneFiles.Describe(name), out file)
                : FileSystemFactory.Create(SceneFiles.Describe(name), out file);
            if (opened != GeneralResult.Ok || file == null)
            {
                return false;
            }

            try
            {
                if (!CreatePart(_parts[partIndex], description, name, file))
                {
                    return false;
                }
            }
            finally
            {
                file.Release();
            }
        }

        Hardpoints? hardpoints = _engine.GetComponent<Hardpoints>();
        if (hardpoints == null)
        {
            Log.Warning("Deform: Unable to acquire IID_IHardpoint, unable to continue");
        }
        Dictionary<uint, (int First, int Second)> pairs = [];
        EnumerateHardpoints((bone, hardpoint) =>
        {
            uint crc = PartName.FromName(hardpoint).Crc;
            (int first, int second) = pairs.TryGetValue(crc, out (int, int) pair) ? pair : (SceneEngine.InvalidIndex, SceneEngine.InvalidIndex);
            if (first == SceneEngine.InvalidIndex)
            {
                first = bone;
            }
            else
            {
                second = bone;
                if (hardpoints == null || hardpoints.Connect(first, PartName.FromName(hardpoint), second, PartName.FromName(hardpoint)) != 0)
                {
                    Log.Error($"Deformable: create: cannot connect parts {hardpoint}<->{hardpoint}");
                }
            }
            pairs[crc] = (first, second);
        });

        foreach (DeformablePart part in _parts)
        {
            SkeletonInstance skeleton = part.Skeleton!;
            for (int boneIndex = 1; boneIndex < skeleton.NextBone; boneIndex++)
            {
                BoneInstance bone = skeleton.Bones[boneIndex];
                if (_engine.GetInstanceParent(bone.Index) == SceneEngine.InvalidIndex)
                {
                    _engine.DestroyInstance(bone.Index);
                    bone.Index = SceneEngine.InvalidIndex;
                }
            }
        }
        return true;
    }

    private bool CreatePart(DeformablePart part, DeformPartDescription description, string name, FileSystem file)
    {
        int slash = name.LastIndexOf('\\');
        string fileName = slash >= 0 ? name[(slash + 1)..] : name;
        int dot = fileName.IndexOf('.');
        string baseName = dot >= 0 ? fileName[..dot] : fileName;

        SkeletonArchetype skeletonArchetype = new(_engine);
        if (!skeletonArchetype.Load("skel_" + baseName, file))
        {
            Log.Warning("couldnt load skeleton");
            skeletonArchetype.Release();
            return false;
        }

        SkeletonInstance skeleton = new(_engine, _component);
        skeleton.Create(skeletonArchetype);

        float[] fractions = new float[MaximumPartMeshes];
        Array.Fill(fractions, 1.0f);

        int lodCount = file.SetCurrentDirectory("MultiLevel") ? ReadFractions(file, fractions) : 1;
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
            uint level = 0;
            nint search = file.FindFirst("Mesh*", out FindData found);
            if (search != FileSystem.InvalidHandle)
            {
                do
                {
                    if (level == 0)
                    {
                        if ((description.Flags & DeformPartFlags.SkipFirstLod) == DeformPartFlags.SkipFirstLod)
                        {
                            continue;
                        }
                    }
                    else if ((description.Flags & DeformPartFlags.SkipHighLods) == DeformPartFlags.SkipHighLods)
                    {
                        break;
                    }

                    if (file.CreateInstance(SceneFiles.Describe(found.Name, search), out FileSystem? meshFile) == GeneralResult.Ok && meshFile != null)
                    {
                        string meshName = baseName + (char)('0' + level);
                        bool dynamic = level < description.DynamicLodCount;

                        DeformableMesh? mesh = _component.CreateMesh(skeleton, meshFile, meshName, dynamic);
                        meshFile.Release();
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
                    else
                    {
                        meshFile?.Release();
                    }
                }
                while (++level != 0 && file.FindNext(search, out found));

                file.FindClose(search);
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
            int root = Root;

            List<int> loose = [];
            foreach (DeformablePart part in _parts)
            {
                part.Skeleton?.GetLooseInstances(loose);
            }

            if (root != SceneEngine.InvalidIndex)
            {
                _engine.DestroyInstance(root);
            }

            foreach (int instance in loose)
            {
                if (instance != root)
                {
                    _engine.DestroyInstance(instance);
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

    public void Render(IRenderCamera camera, IMaterial? material, Meshes.RenderFlags flags)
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

        if (visibility >= Visibility.PartiallyVisible && _component.Graphics != null)
        {
            Visibility childVisibility = _component.Graphics.RenderInstance(camera, Root, 1.0f,
                flags | Meshes.RenderFlags.DontCullFrustum | Meshes.RenderFlags.RelativeLod, material);
            visibility = CombineVisibility(visibility, childVisibility);
        }
    }

    public int StartMotion(ScriptSet? set, string scriptName, float startTime, float transitionDuration, float timeScale = 1.0f,
        float weight = 1.0f, AnimationFlags flags = AnimationFlags.Forward, float heading = -1.0f, nint motionUserData = 0)
    {
        int result = -1;

        Update();

        int instance = _animation.CreateScriptInstance(set, Root, scriptName, this, motionUserData);
        if (instance == -1)
        {
            return result;
        }

        Vector position = RootTransform.Translation;

        float scale = 1.0f;

        Vector offset = new(0, 0, 0);
        if (startTime > 0)
        {
            if (_animation.GetRootOffset(instance, out Vector rootOffset, flags, startTime, timeScale, transitionDuration, weight, scale))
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

        float animationHeight = _animation.GetScriptStartHeight(set, scriptName, out float scriptStartHeight) ? scale * scriptStartHeight : _lastHeight;

        float startHeight = FloorHeight + animationHeight;
        Vector heightPosition = offset + new Vector(position.X, startHeight, position.Z);

        Quaternion headingQuaternion = heading < 0 ? GetHeadingQuaternion(RootTransform.Orientation) : new Quaternion(new Vector(0, 1, 0), heading);

        Transform start = new(new Matrix3(headingQuaternion), heightPosition);

        if (0 <= _animation.ScriptStart(instance, flags, startTime, timeScale, transitionDuration, weight, scale, start))
        {
            _activeScripts.Add(new ScriptLink { Instance = instance });
            result = instance;
        }
        else
        {
            _animation.ReleaseScriptInstance(instance);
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

    public void StopSingleMotion(int instance)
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
                if (link.Aim!.Done && (link.Aim.Channels.Count == 0 || !_animation.ChannelInUse(link.Aim.Channels[0])))
                {
                    link.Release(_animation);
                    remove = true;
                }
            }
            else if (_animation.ScriptIsDone(link.Instance))
            {
                _animation.ReleaseScriptInstance(link.Instance);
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
            if (_animation.GetScriptStartHeight(link.Instance, out float scriptStartHeight))
            {
                _animation.GetRootData(link.Instance, out _, out Vector offset);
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

            _animation.ChangeScriptPosition(link.Instance, adjusted);
            changed = true;
        }

        if (!changed)
        {
            newPosition.Y = _lastHeight + FloorHeight;
        }

        _engine.SetPosition(Root, newPosition);
    }

    public void SetOrientation(in Matrix3 orientation)
    {
        foreach (ScriptLink link in _activeScripts)
        {
            if (!link.IsAim)
            {
                _animation.ChangeScriptOrientation(link.Instance, orientation);
            }
        }

        _engine.SetOrientation(Root, orientation);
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
            if (_animation.GetScriptStartHeight(link.Instance, out float scriptStartHeight))
            {
                _animation.GetRootData(link.Instance, out Vector absolute, out Vector offset);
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
                _animation.AdjustStartPosition(link.Instance, new Vector(0, difference, 0));
            }
        }
    }

    private const float FloatEpsilon = 1.192092896e-07f;

    public int GetActiveScriptCount()
    {
        Update();
        return _activeScripts.Count;
    }

    public void EnumerateHardpoints(Action<int, string> callback)
    {
        Hardpoints? hardpoints = _engine.GetComponent<Hardpoints>();
        if (hardpoints == null)
        {
            Log.Warning("Deform: Unable to acquire IID_IHardpoint, unable to continue");
            return;
        }

        foreach (DeformablePart part in _parts)
        {
            SkeletonInstance skeleton = part.Skeleton!;
            for (int boneIndex = 0; boneIndex < skeleton.NextBone; boneIndex++)
            {
                int bone = skeleton.Bones[boneIndex].Index;
                hardpoints.EnumerateHardpoints(name => callback(bone, name), skeleton.Archetype!.Bones[boneIndex].Archetype);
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
        int root = Root;

        List<int> chain = [];
        bool childOffset = false;

        for (int instance = description.EndEffector; instance != description.Root; instance = _engine.GetInstanceParent(instance))
        {
            JointInfo? joint = instance != SceneEngine.InvalidIndex ? _engine.GetJointInfo(instance) : null;
            if (joint is not JointInfo info)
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
            _animation.IsInstanceExcluded(chain[chainIndex], out bool blocked);
            if (blocked)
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

            foreach (int joint in chain)
            {
                _animation.IncludeInstance(joint);
            }
            return null;
        }

        chain.Reverse();
        int[] joints = [.. chain];

        IKScriptLink aim = new(_engine, _animation, description, joints, childOffset);
        ScriptLink link = new() { Aim = aim };
        _activeScripts.Add(link);

        StartParameters parameters = new()
        {
            TransitionDuration = transitionDuration,
            Flags = (description.Flags & AimFlags.Overlay) != 0 ? AnimationFlags.Overlay : 0,
        };

        Span<float> state = new float[7];
        for (int jointIndex = 0; jointIndex < joints.Length; jointIndex++)
        {
            Target target = new() { Type = TargetType.Joint, Instance = joints[jointIndex] };

            ChannelObject? channel = _animation.CreateChannelInstance(aim, ChannelArchetype.QuaternionType, target, root);
            aim.Channels.Add(channel);
            _animation.Start(channel, parameters);

            Quaternion.Identity.CopyTo(state);
            _engine.GetJointState(joints[jointIndex], state);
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

        for (int instance = aim.EndEffector; instance != aim.Root && instance != SceneEngine.InvalidIndex; instance = _engine.GetInstanceParent(instance))
        {
            _animation.IncludeInstance(instance);
        }
    }

    private ScriptLink? FindScript(ChannelObject channel)
    {
        foreach (ScriptLink link in _activeScripts)
        {
            if (!link.IsAim && _animation.ScriptContainsChannel(link.Instance, channel))
            {
                return link;
            }
        }
        return null;
    }

    void IAnimationEventHandler.OnEvent(nint userSupplied, ReadOnlySpan<AnimationEvent> events)
    {
    }

    void IAnimationEventHandler.OnLoop(ChannelObject channel, ref Transform transform, nint userSupplied)
    {
        if (FindScript(channel) is not ScriptLink link)
        {
            return;
        }

        Vector position = transform.Translation;

        float animationHeight = _animation.GetScriptStartHeight(link.Instance, out float scriptStartHeight) ? scriptStartHeight : _lastHeight;

        float height = FloorHeight + animationHeight;

        transform.Translation = new Vector(position.X, height, position.Z);
        transform.Orientation = new Matrix3(GetHeadingQuaternion(transform.Orientation));
    }
}
