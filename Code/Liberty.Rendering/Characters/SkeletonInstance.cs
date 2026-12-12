using System.Collections.Generic;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public sealed class SkeletonInstance
{
    private readonly SceneEngine _engine;
    private readonly DeformableComponent _component;

    internal SkeletonInstance(SceneEngine engine, DeformableComponent component)
    {
        _engine = engine;
        _component = component;
    }

    public SkeletonArchetype? Archetype { get; private set; }

    public BoneInstance[] Bones { get; private set; } = [];

    public int NextBone { get; private set; }

    public int Root => Bones[0].Index;

    public void Create(SkeletonArchetype archetype)
    {
        Archetype = archetype;

        Bones = new BoneInstance[archetype.Bones.Count > 0 ? archetype.Bones.Count : 1];
        for (int boneIndex = 0; boneIndex < Bones.Length; boneIndex++)
        {
            Bones[boneIndex] = new BoneInstance();
        }

        _component.CreateInstanceCallback = OnCreateInstance;
        int instance = _engine.CreateInstance(archetype.Root, null);
        _component.CreateInstanceCallback = null;

        if (instance != SceneEngine.InvalidIndex)
        {
            for (int boneIndex = 0; boneIndex < archetype.Bones.Count; boneIndex++)
            {
                if (Bones[boneIndex].Index == SceneEngine.InvalidIndex)
                {
                    int boneInstance = _engine.CreateInstance(archetype.Bones[boneIndex].Archetype, null);
                    if (boneInstance != SceneEngine.InvalidIndex)
                    {
                        Attach(boneIndex, boneInstance).Tracked = true;
                    }
                }
            }
        }
    }

    public void GetLooseInstances(List<int> loose)
    {
        foreach (BoneInstance bone in Bones)
        {
            if (bone.Index != SceneEngine.InvalidIndex && _engine.GetInstanceParent(bone.Index) == SceneEngine.InvalidIndex)
            {
                loose.Add(bone.Index);
            }
        }
    }

    private bool OnCreateInstance(int instance, int archetype)
    {
        bool result = false;
        for (int boneIndex = NextBone; boneIndex < Archetype!.Bones.Count; boneIndex++)
        {
            result = Archetype.Bones[boneIndex].Archetype == archetype;
            if (result)
            {
                NextBone = boneIndex;
                Attach(NextBone, instance);
                NextBone++;
                break;
            }
        }
        return result;
    }

    private BoneInstance Attach(int boneIndex, int instance)
    {
        BoneInstance handler = Bones[boneIndex];
        handler.Tracked = boneIndex == 0;
        handler.Archetype = Archetype!.Bones[boneIndex];
        _engine.SetInstanceHandler(instance, handler);
        return handler;
    }

    public void Release() => Archetype?.Release();
}
