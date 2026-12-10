using Liberty.Engine.Cameras;
using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.FileSystems;
using Liberty.Platform;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Characters;

public sealed class ScriptLink
{
    internal bool IsAim => Aim != null;

    internal int Instance { get; set; } = -1;

    internal IKScriptLink? Aim { get; init; }

    internal float StartHeight { get; set; }

    internal void Release(AnimationComponent animation)
    {
        if (Aim != null)
        {
            Aim.Release();
        }
        else
        {
            animation.ReleaseScriptInstance(Instance);
            Instance = -1;
        }
    }
}

public sealed class DeformableObject : IAnimationEventHandler
{
    private const int MaximumPartMeshes = 8;

    private readonly DeformableComponent component;
    private readonly SceneEngine engine;
    private readonly AnimationComponent animation;
    private readonly List<ScriptLink> activeScripts = [];
    private DeformablePart[] parts = [];
    private IDeformableEventHandler? callback;
    private nint userData;
    private float lastHeight;
    private float deformTimer;

    internal DeformableObject(DeformableComponent component, SceneEngine engine, AnimationComponent animation)
    {
        this.component = component;
        this.engine = engine;
        this.animation = animation;

        deformTimer = component.DeformPeriod > 0 ? Random.Shared.NextSingle() * component.DeformPeriod : component.DeformPeriod;
    }

    public IReadOnlyList<DeformablePart> Parts => parts;

    public float FloorHeight { get; private set; }

    public int Root => parts.Length == 0 || parts[0].Skeleton == null ? SceneEngine.InvalidIndex : parts[0].Skeleton!.Root;

    private Transform RootTransform => parts[0].Skeleton!.Bones[0].Transform;

    private static Quaternion GetHeadingQuaternion(in Matrix3 r)
    {
        Vector heading = r.GetK();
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
        int n = (int)Math.Min((uint)fractions.Length, count);

        byte[] bytes = new byte[n * sizeof(float)];
        file.Read(handle, bytes, out uint read);
        Buffer.BlockCopy(bytes, 0, fractions, 0, (int)Math.Min(read, (uint)bytes.Length) / sizeof(float) * sizeof(float));
        file.CloseHandle(handle);
        return n;
    }

    internal bool Create(DeformPartDesc[] descriptions, IDeformableEventHandler? handler, nint data)
    {
        callback = handler;
        userData = data;

        parts = new DeformablePart[descriptions.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i] = new DeformablePart(component);
        }

        for (int i = 0; i < parts.Length; i++)
        {
            DeformPartDesc description = descriptions[i];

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
            GenResult opened = parent != null
                ? parent.CreateInstance(SceneFiles.Describe(name), out file)
                : FileSystemFactory.Create(SceneFiles.Describe(name), out file);
            if (opened != GenResult.Ok || file == null)
            {
                return false;
            }

            try
            {
                if (!CreatePart(parts[i], description, name, file))
                {
                    return false;
                }
            }
            finally
            {
                file.Release();
            }
        }

        Hardpoints? hardpoints = engine.GetComponent<Hardpoints>();
        if (hardpoints == null)
        {
            Log.Warning("Deform: Unable to acquire IID_IHardpoint, unable to continue");
        }
        Dictionary<uint, (int First, int Second)> pairs = [];
        EnumerateHardpoints((bone, hardpoint) =>
        {
            uint crc = PartName.Of(hardpoint).Crc;
            (int first, int second) = pairs.TryGetValue(crc, out (int, int) pair) ? pair : (SceneEngine.InvalidIndex, SceneEngine.InvalidIndex);
            if (first == SceneEngine.InvalidIndex)
            {
                first = bone;
            }
            else
            {
                second = bone;
                if (hardpoints == null || hardpoints.Connect(first, PartName.Of(hardpoint), second, PartName.Of(hardpoint)) != 0)
                {
                    Log.Error($"Deformable: create: cannot connect parts {hardpoint}<->{hardpoint}");
                }
            }
            pairs[crc] = (first, second);
        });

        foreach (DeformablePart part in parts)
        {
            SkeletonInstance skeleton = part.Skeleton!;
            for (int j = 1; j < skeleton.NextBone; j++)
            {
                BoneInstance bone = skeleton.Bones[j];
                if (engine.GetInstanceParent(bone.Index) == SceneEngine.InvalidIndex)
                {
                    engine.DestroyInstance(bone.Index);
                    bone.Index = SceneEngine.InvalidIndex;
                }
            }
        }
        return true;
    }

    private bool CreatePart(DeformablePart part, DeformPartDesc description, string name, FileSystem file)
    {
        int slash = name.LastIndexOf('\\');
        string fileName = slash >= 0 ? name[(slash + 1)..] : name;
        int dot = fileName.IndexOf('.');
        string baseName = dot >= 0 ? fileName[..dot] : fileName;

        SkeletonArchetype skeletonArchetype = new(engine);
        if (!skeletonArchetype.Load("skel_" + baseName, file))
        {
            Log.Warning("couldnt load skeleton");
            skeletonArchetype.Release();
            return false;
        }

        SkeletonInstance skeleton = new(engine, component);
        skeleton.Create(skeletonArchetype);

        float[] fractions = new float[MaximumPartMeshes];
        Array.Fill(fractions, 1.0f);

        int numLods = file.SetCurrentDirectory("MultiLevel") ? ReadFractions(file, fractions) : 1;
        if (numLods > description.NumMeshes)
        {
            numLods = description.NumMeshes;
        }

        List<DeformableMesh> meshes = [];

        if (numLods <= 0)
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
                        if ((description.Flags & DeformPartDesc.SkipFirstLod) == DeformPartDesc.SkipFirstLod)
                        {
                            continue;
                        }
                    }
                    else if ((description.Flags & DeformPartDesc.SkipHighLods) == DeformPartDesc.SkipHighLods)
                    {
                        break;
                    }

                    if (file.CreateInstance(SceneFiles.Describe(found.Name, search), out FileSystem? meshFile) == GenResult.Ok && meshFile != null)
                    {
                        string meshName = baseName + (char)('0' + level);
                        bool dynamic = level < description.NumDynamicLods;

                        DeformableMesh? mesh = component.CreateMesh(skeleton, meshFile, meshName, dynamic);
                        meshFile.Release();
                        if (mesh != null)
                        {
                            description.Meshes[meshes.Count].LodFraction = fractions[level < MaximumPartMeshes ? level : MaximumPartMeshes - 1];
                            meshes.Add(mesh);
                            if (meshes.Count >= numLods)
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

        description.NumMeshes = meshes.Count;

        if (!part.Create(skeleton, [.. meshes]))
        {
            Log.Warning("warning: couldnt create part.");
        }
        return true;
    }

    internal void Destroy()
    {
        foreach (ScriptLink link in activeScripts)
        {
            link.Release(animation);
        }
        activeScripts.Clear();

        if (parts.Length != 0)
        {
            int root = Root;

            List<int> loose = [];
            foreach (DeformablePart part in parts)
            {
                part.Skeleton?.GetLooseInstances(loose);
            }

            if (root != SceneEngine.InvalidIndex)
            {
                engine.DestroyInstance(root);
            }

            foreach (int instance in loose)
            {
                if (instance != root)
                {
                    engine.DestroyInstance(instance);
                }
            }

            for (int i = parts.Length - 1; i >= 0; i--)
            {
                parts[i].Destroy();
            }
            parts = [];
        }
    }

    public void Deform(ReadOnlySpan<int> meshIndex, float dt)
    {
        bool changed = false;
        for (int i = 0; i < parts.Length; i++)
        {
            changed |= parts[i].SetMesh(meshIndex[i]);
        }

        if (changed)
        {
            deformTimer = -1.0f;
        }

        deformTimer -= dt;
        if (deformTimer <= 0)
        {
            deformTimer = component.DeformPeriod;
            foreach (DeformablePart part in parts)
            {
                part.Deform(dt);
            }
        }
    }

    private static Visibility CombineVisibility(Visibility a, Visibility b)
    {
        if (a != b)
        {
            if (a < b)
            {
                a = b;
            }
            if (a >= Visibility.PartiallyVisible)
            {
                a = Visibility.PartiallyVisible;
            }
        }
        return a;
    }

    public Visibility Render(IRenderCamera camera, IMaterial? material, uint flags)
    {
        Visibility visibility = Visibility.Unknown;

        float radius = 0;
        Vector center = new(0, 0, 0);

        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].GetBoundingSphere(out float partRadius, out Vector partCenter))
            {
                radius = partRadius;
                center = partCenter;
            }

            Vector viewPosition = camera.InverseTransform * center;
            Visibility partVisibility = camera.ObjectVisibility(viewPosition, radius);
            if (partVisibility > Visibility.SubPixel)
            {
                parts[i].Render(camera);
            }

            visibility = i == 0 ? partVisibility : CombineVisibility(visibility, partVisibility);
        }

        if (visibility >= Visibility.PartiallyVisible && component.Graphics != null)
        {
            const uint DontCullFrustum = 0x0100;
            const uint RelativeLod = 0x0008;
            Visibility childVisibility = component.Graphics.RenderInstance(camera, Root, 1.0f, flags | DontCullFrustum | RelativeLod, material);
            visibility = CombineVisibility(visibility, childVisibility);
        }
        return visibility;
    }

    public int StartMotion(ScriptSet? set, string scriptName, float startTime, float transitionDuration, float timeScale = 1.0f,
        float weight = 1.0f, uint flags = AnimationFlags.Forward, float heading = -1.0f, nint motionUserData = 0)
    {
        int result = -1;

        Update();

        int instance = animation.CreateScriptInstance(set, Root, scriptName, this, motionUserData != 0 ? motionUserData : userData);
        if (instance == -1)
        {
            return result;
        }

        Vector position = RootTransform.Translation;

        float scale = 1.0f;

        Vector offset = new(0, 0, 0);
        if (startTime > 0)
        {
            if (animation.GetRootOffset(instance, out Vector rootOffset, flags, startTime, timeScale, transitionDuration, weight, scale))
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

        float animationHeight = animation.GetScriptStartHeight(set, scriptName, out float scriptStartHeight) ? scale * scriptStartHeight : lastHeight;

        float startHeight = FloorHeight + animationHeight;
        Vector heightPosition = offset + new Vector(position.X, startHeight, position.Z);

        Quaternion headingQuaternion = heading < 0 ? GetHeadingQuaternion(RootTransform.Orientation) : new Quaternion(new Vector(0, 1, 0), heading);

        Transform start = new(new Matrix3(headingQuaternion), heightPosition);

        if (0 <= animation.ScriptStart(instance, flags, startTime, timeScale, transitionDuration, weight, scale, start))
        {
            activeScripts.Add(new ScriptLink { Instance = instance, StartHeight = startHeight });
            result = instance;
        }
        else
        {
            animation.ReleaseScriptInstance(instance);
        }
        return result;
    }

    public void StopMotion()
    {
        foreach (ScriptLink link in activeScripts)
        {
            link.Release(animation);
        }
        activeScripts.Clear();
    }

    public void StopSingleMotion(int instance)
    {
        for (int i = 0; i < activeScripts.Count; i++)
        {
            ScriptLink link = activeScripts[i];
            if (!link.IsAim && link.Instance == instance)
            {
                link.Release(animation);
                activeScripts.RemoveAt(i);
                break;
            }
        }
    }

    private void Update()
    {
        for (int i = 0; i < activeScripts.Count;)
        {
            ScriptLink link = activeScripts[i];
            bool remove = false;

            if (link.IsAim)
            {
                if (link.Aim!.Done && (link.Aim.Channels.Count == 0 || !animation.ChannelInUse(link.Aim.Channels[0])))
                {
                    link.Release(animation);
                    remove = true;
                }
            }
            else if (animation.ScriptIsDone(link.Instance))
            {
                animation.ReleaseScriptInstance(link.Instance);
                remove = true;
            }

            if (remove)
            {
                activeScripts.RemoveAt(i);
            }
            else
            {
                i++;
            }
        }

        if (activeScripts.Count == 0)
        {
            lastHeight = RootTransform.Translation.Y - FloorHeight;
        }
    }

    public void SetPosition(in Vector position)
    {
        Update();

        Vector newPosition = position;
        bool changed = false;

        foreach (ScriptLink link in activeScripts)
        {
            if (link.IsAim)
            {
                continue;
            }

            float animationHeight;
            float heightChange;
            if (animation.GetScriptStartHeight(link.Instance, out float scriptStartHeight))
            {
                animation.GetRootData(link.Instance, out _, out Vector offset);
                heightChange = offset.Y;
                animationHeight = scriptStartHeight;
            }
            else
            {
                animationHeight = lastHeight;
                heightChange = 0;
            }

            float desiredRelativeHeight = animationHeight + heightChange;
            float desiredHeight = FloorHeight + desiredRelativeHeight;

            Vector adjusted = position;
            adjusted.Y = desiredHeight;
            newPosition = adjusted;

            animation.ChangeScriptPosition(link.Instance, adjusted);
            changed = true;
        }

        if (!changed)
        {
            newPosition.Y = lastHeight + FloorHeight;
        }

        engine.SetPosition(Root, newPosition);
    }

    public void SetOrientation(in Matrix3 orientation)
    {
        foreach (ScriptLink link in activeScripts)
        {
            if (!link.IsAim)
            {
                animation.ChangeScriptOrientation(link.Instance, orientation);
            }
        }

        engine.SetOrientation(Root, orientation);
    }

    public void SetFloorHeight(float height)
    {
        FloorHeight = height;

        Update();

        foreach (ScriptLink link in activeScripts)
        {
            if (link.IsAim)
            {
                continue;
            }

            float heightChange;
            float currentHeight;
            float animationHeight;
            if (animation.GetScriptStartHeight(link.Instance, out float scriptStartHeight))
            {
                animation.GetRootData(link.Instance, out Vector absolute, out Vector offset);
                currentHeight = absolute.Y;
                heightChange = offset.Y;
                animationHeight = scriptStartHeight;
            }
            else
            {
                animationHeight = lastHeight;
                heightChange = 0;
                currentHeight = RootTransform.Translation.Y;
            }

            float desiredRelativeHeight = animationHeight + heightChange;
            float desiredHeight = FloorHeight + desiredRelativeHeight;

            float difference = desiredHeight - currentHeight;
            if (Math.Abs(difference) > FloatEpsilon)
            {
                animation.AdjustStartPosition(link.Instance, new Vector(0, difference, 0));
            }
        }
    }

    private const float FloatEpsilon = 1.192092896e-07f;

    public int GetNumActiveScripts()
    {
        Update();
        return activeScripts.Count;
    }

    public bool EnumerateHardpoints(Action<int, string> callback)
    {
        Hardpoints? hardpoints = engine.GetComponent<Hardpoints>();
        if (hardpoints == null)
        {
            Log.Warning("Deform: Unable to acquire IID_IHardpoint, unable to continue");
            return false;
        }

        foreach (DeformablePart part in parts)
        {
            SkeletonInstance skeleton = part.Skeleton!;
            for (int j = 0; j < skeleton.NextBone; j++)
            {
                int bone = skeleton.Bones[j].Index;
                hardpoints.EnumerateHardpoints(name => callback(bone, name), skeleton.Archetype!.Bones[j].Archetype);
            }
        }
        return true;
    }

    public bool GetBoundingSphere(out float radius, out Vector center)
    {
        radius = 0;
        center = default;

        if (parts.Length == 0)
        {
            return false;
        }

        float r = 0;
        Vector c = new(0, 0, 0);
        bool found = false;

        foreach (DeformablePart part in parts)
        {
            if (part.GetBoundingSphere(out float partRadius, out Vector partCenter))
            {
                if (!found)
                {
                    r = partRadius;
                    c = partCenter;
                    found = true;
                }
                else
                {
                    partRadius += (partCenter - c).Magnitude();
                    if (partRadius > r)
                    {
                        r = partRadius;
                    }
                }
            }
        }

        bool result = r > 0;
        if (result)
        {
            center = c;
            radius = r;
        }
        return result;
    }

    public ScriptLink? StartAim(AimDesc description, float transitionDuration)
    {
        int root = Root;

        List<int> chain = [];
        bool childOffset = false;

        for (int instance = description.EndEffector; instance != description.Root; instance = engine.GetInstanceParent(instance))
        {
            JointInfo? joint = instance != SceneEngine.InvalidIndex ? engine.GetJointInfo(instance) : null;
            if (joint is not JointInfo info)
            {
                Log.Warning("deform::start_aim(): root is not above the end effector -- exiting");
                return null;
            }

            if (info.Type == JointType.Spherical)
            {
                float magnitude = info.ChildPoint.Magnitude();
                childOffset = magnitude > 1e-5;
            }

            chain.Add(instance);
        }

        for (int n = 0; n < chain.Count; n++)
        {
            animation.IsInstanceExcluded(chain[n], out bool blocked);
            if (blocked)
            {
                while (n-- > 0)
                {
                    animation.IncludeInstance(chain[n]);
                }

                Log.Warning("deform::start_aim(): instance blocked -- exiting");
                return null;
            }

            animation.ExcludeInstance(chain[n]);
        }

        if (chain.Count > IKScriptLink.MaximumJoints)
        {
            Log.Warning($"too many joints specified for ik event. {chain.Count} / {IKScriptLink.MaximumJoints}");

            foreach (int joint in chain)
            {
                animation.IncludeInstance(joint);
            }
            return null;
        }

        chain.Reverse();
        int[] joints = [.. chain];

        IKScriptLink aim = new(engine, animation, description, joints, childOffset);
        ScriptLink link = new() { Aim = aim };
        activeScripts.Add(link);

        StartParameters parameters = new()
        {
            TransitionDuration = transitionDuration,
            Flags = (description.Flags & AimDesc.Overlay) != 0 ? AnimationFlags.Overlay : 0,
        };

        Span<float> state = stackalloc float[7];
        for (int i = 0; i < joints.Length; i++)
        {
            Target target = new() { Type = TargetType.Joint, Instance = joints[i] };

            ChannelObject? channel = animation.CreateChannelInstance(aim, ChannelArchetype.QuaternionType, target, root);
            aim.Channels.Add(channel);
            animation.Start(channel, parameters);

            Quaternion.Identity.CopyTo(state);
            engine.GetJointState(joints[i], JointStateType.Basic, state);
            aim.Rmid[i] = new Matrix3(Quaternion.From(state));

            foreach (int locked in description.LockedChildren)
            {
                if (locked == joints[i])
                {
                    aim.Locked[i] = true;
                    break;
                }
            }
        }

        return link;
    }

    public void EndAim(ScriptLink? handle)
    {
        if (handle == null || !activeScripts.Contains(handle) || handle.Aim is not IKScriptLink aim)
        {
            return;
        }

        aim.Done = true;

        for (int instance = aim.EndEffector; instance != aim.Root && instance != SceneEngine.InvalidIndex; instance = engine.GetInstanceParent(instance))
        {
            animation.IncludeInstance(instance);
        }
    }

    private ScriptLink? FindScript(ChannelObject channel)
    {
        foreach (ScriptLink link in activeScripts)
        {
            if (!link.IsAim && animation.ScriptContainsChannel(link.Instance, channel))
            {
                return link;
            }
        }
        return null;
    }

    void IAnimationEventHandler.OnEvent(ChannelObject channel, nint userSupplied, ReadOnlySpan<AnimationEvent> events)
    {
        if (callback == null)
        {
            return;
        }

        string? scriptName = null;
        if (FindScript(channel) is ScriptLink link)
        {
            animation.GetInstanceName(link.Instance, out scriptName);
        }

        callback.OnEvent(scriptName, userSupplied, events);
    }

    void IAnimationEventHandler.OnLoop(ChannelObject channel, ref Transform transform, nint userSupplied)
    {
        if (FindScript(channel) is not ScriptLink link)
        {
            return;
        }

        Vector position = transform.Translation;

        float animationHeight = animation.GetScriptStartHeight(link.Instance, out float scriptStartHeight) ? scriptStartHeight : lastHeight;

        float height = FloorHeight + animationHeight;

        transform.Translation = new Vector(position.X, height, position.Z);
        transform.Orientation = new Matrix3(GetHeadingQuaternion(transform.Orientation));

        callback?.OnLoop(channel, ref transform, userSupplied);
    }
}
