using System;
using System.Collections.Generic;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public sealed class SkeletonInstance
{
    private readonly SceneEngine _engine;
    private readonly DeformableComponent _component;

    internal SkeletonInstance(SceneEngine engine, DeformableComponent component, SkeletonArchetype archetype)
    {
        _engine = engine;
        _component = component;
        Archetype = archetype;

        Bones = new BoneInstance[archetype.Bones.Count > 0 ? archetype.Bones.Count : 1];
        for (int boneIndex = 0; boneIndex < Bones.Length; boneIndex++)
        {
            Bones[boneIndex] = new BoneInstance();
        }

        _component.CreateInstanceCallback = OnCreateInstance;
        EngineInstance? instance = _engine.CreateInstance(archetype.Root, null);
        _component.CreateInstanceCallback = null;

        if (instance != null)
        {
            for (int boneIndex = 0; boneIndex < archetype.Bones.Count; boneIndex++)
            {
                if (Bones[boneIndex].Instance == null)
                {
                    EngineInstance? boneInstance = _engine.CreateInstance(archetype.Bones[boneIndex].Archetype, null);
                    if (boneInstance != null)
                    {
                        Attach(boneIndex, boneInstance).Tracked = true;
                    }
                }
            }
        }
    }

    public SkeletonArchetype Archetype { get; }

    public BoneInstance[] Bones { get; }

    public int NextBone { get; private set; }

    public EngineInstance? Root => Bones[0].Instance;

    public void GetLooseInstances(List<EngineInstance> loose)
    {
        foreach (BoneInstance bone in Bones)
        {
            if (bone.Instance is { Parent: null } instance)
            {
                loose.Add(instance);
            }
        }
    }

    private bool OnCreateInstance(EngineInstance instance)
    {
        bool result = false;
        for (int boneIndex = NextBone; boneIndex < Archetype.Bones.Count; boneIndex++)
        {
            result = Archetype.Bones[boneIndex].Archetype == instance.Archetype;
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

    private BoneInstance Attach(int boneIndex, EngineInstance instance)
    {
        BoneInstance handler = Bones[boneIndex];
        handler.Tracked = boneIndex == 0;
        handler.Archetype = Archetype.Bones[boneIndex];
        instance?.Handler = handler;
        return handler;
    }

    public void Release() => Archetype.Release();
}
