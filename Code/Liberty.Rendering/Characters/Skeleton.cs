using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files.FileSystems;

namespace Liberty.Rendering.Characters;

public sealed class BoneArchetype
{
    public int Archetype { get; init; } = SceneEngine.InvalidIndex;

    public Transform BoneToRoot { get; init; }
}

public sealed class SkeletonArchetype(SceneEngine engine)
{
    public List<BoneArchetype> Bones { get; } = [];

    public int Root { get; private set; } = SceneEngine.InvalidIndex;

    public bool Load(string name, FileSystem file)
    {
        nint search = file.FindFirst("*.3db", out FindData found);
        if (search != FileSystem.InvalidHandle)
        {
            do
            {
                if (file.CreateInstance(SceneFiles.Describe(found.Name, search), out FileSystem? boneFile) == GenResult.Ok && boneFile != null)
                {
                    bool inDirectory = boneFile.SetCurrentDirectory("DFMSkeleton");
                    Transform boneToRoot = default;
                    bool read = SceneFiles.ReadValue(boneFile, "Bone to root", ref boneToRoot);
                    if (inDirectory)
                    {
                        file.SetCurrentDirectory("..");
                    }

                    if (read)
                    {
                        Bones.Add(new BoneArchetype
                        {
                            Archetype = engine.CreateArchetype(PartName.Of(found.Name), boneFile),
                            BoneToRoot = boneToRoot,
                        });
                    }
                }
                boneFile?.Release();
            }
            while (file.FindNext(search, out found));

            file.FindClose(search);
        }

        FileSystem? searchPath = engine.SearchPath;
        engine.SearchPath = file;

        Root = engine.CreateArchetype(PartName.Of(name), file);

        engine.SearchPath = searchPath;

        return Root != SceneEngine.InvalidIndex;
    }

    public void Release()
    {
        foreach (BoneArchetype bone in Bones)
        {
            if (bone.Archetype != SceneEngine.InvalidIndex)
            {
                engine.ReleaseArchetype(bone.Archetype);
            }
        }

        if (Root != SceneEngine.InvalidIndex)
        {
            engine.ReleaseArchetype(Root);
        }
        Bones.Clear();
        Root = SceneEngine.InvalidIndex;
    }
}

public sealed class BoneInstance : IInstanceHandler
{
    public int Index { get; set; } = SceneEngine.InvalidIndex;

    public BoneArchetype? Archetype { get; set; }

    public Transform Transform;

    public bool Tracked { get; set; }

    public bool Changed { get; set; }

    public Transform Skin;

    public void Update(in Transform worldToRoot) => Skin = worldToRoot * (Transform * Archetype!.BoneToRoot);

    public void InitializeInstance(int instance) => Index = instance;

    public void CreateInstance(int instance)
    {
    }

    public void DestroyInstance(int instance)
    {
    }

    public void SetPosition(int instance, in Vector position)
    {
        Transform.Translation = position;
        if (Tracked)
        {
            Changed = true;
        }
    }

    public Vector GetPosition(int instance) => Transform.Translation;

    public void SetOrientation(int instance, in Matrix3 orientation)
    {
        Transform.Orientation = orientation;
        if (Tracked)
        {
            Changed = true;
        }
    }

    public Matrix3 GetOrientation(int instance) => Transform.Orientation;

    public void SetTransform(int instance, in Transform transform)
    {
        Transform = transform;
        if (Tracked)
        {
            Changed = true;
        }
    }

    public Transform GetTransform(int instance) => Transform;

    public void GetCenteredRadius(int instance, out float radius, out Vector center)
    {
        radius = 0;
        center = new Vector(0, 0, 0);
    }

    public void SetCenteredRadius(int instance, float radius, in Vector center)
    {
    }

    public void SetInstanceFlags(int instance, uint flags)
    {
    }

    public uint GetInstanceFlags(int instance) => 0;

    public bool JointChanged(int instance)
    {
        if (Changed)
        {
            return false;
        }
        Changed = true;
        return !Tracked;
    }
}

public sealed class SkeletonInstance
{
    private readonly SceneEngine engine;
    private readonly DeformableComponent component;

    internal SkeletonInstance(SceneEngine engine, DeformableComponent component)
    {
        this.engine = engine;
        this.component = component;
    }

    public SkeletonArchetype? Archetype { get; private set; }

    public BoneInstance[] Bones { get; private set; } = [];

    public int NextBone { get; private set; }

    public int Root => Bones[0].Index;

    public bool Create(SkeletonArchetype archetype)
    {
        Archetype = archetype;

        Bones = new BoneInstance[archetype.Bones.Count > 0 ? archetype.Bones.Count : 1];
        for (int i = 0; i < Bones.Length; i++)
        {
            Bones[i] = new BoneInstance();
        }

        component.CreateInstanceCallback = OnCreateInstance;
        int instance = engine.CreateInstance(archetype.Root, null);
        component.CreateInstanceCallback = null;

        if (instance != SceneEngine.InvalidIndex)
        {
            for (int i = 0; i < archetype.Bones.Count; i++)
            {
                if (Bones[i].Index == SceneEngine.InvalidIndex)
                {
                    int boneInstance = engine.CreateInstance(archetype.Bones[i].Archetype, null);
                    if (boneInstance != SceneEngine.InvalidIndex)
                    {
                        Attach(i, boneInstance).Tracked = true;
                    }
                }
            }
        }
        return true;
    }

    public void GetLooseInstances(List<int> loose)
    {
        foreach (BoneInstance bone in Bones)
        {
            if (bone.Index != SceneEngine.InvalidIndex && engine.GetInstanceParent(bone.Index) == SceneEngine.InvalidIndex)
            {
                loose.Add(bone.Index);
            }
        }
    }

    private bool OnCreateInstance(int instance, int archetype)
    {
        bool result = false;
        for (int i = NextBone; i < Archetype!.Bones.Count; i++)
        {
            result = Archetype.Bones[i].Archetype == archetype;
            if (result)
            {
                NextBone = i;
                Attach(NextBone, instance);
                NextBone++;
                break;
            }
        }
        return result;
    }

    private BoneInstance Attach(int bone, int instance)
    {
        BoneInstance handler = Bones[bone];
        handler.Tracked = bone == 0;
        handler.Archetype = Archetype!.Bones[bone];
        engine.SetInstanceHandler(instance, handler);
        return handler;
    }

    public void Release() => Archetype?.Release();
}
