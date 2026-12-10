using System;
using System.Collections.Generic;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.FileSystems;
using Liberty.Files.Profile;
using Liberty.Platform;

namespace Liberty.Rendering.Characters;

public sealed class DeformableComponent(ProfileSection? section) : IEngineComponent
{
    private readonly Dictionary<uint, DeformableMesh> meshes = [];
    private SceneEngine? engine;
    private AnimationComponent? animation;

    public float DeformPeriod { get; } = section?.GetUnsigned("DeformRate", 0) is uint rate and not 0 ? 1.0f / rate : 0;

    internal SceneEngine? Engine => engine;

    public IDeformableGraphics? Graphics { get; set; }

    internal Func<int, int, bool>? CreateInstanceCallback { get; set; }

    public bool Initialize(SceneEngine sceneEngine)
    {
        engine = sceneEngine;
        animation = sceneEngine.GetComponent<AnimationComponent>();
        if (animation == null)
        {
            Log.Error("Deform: Initialize: Unable to acquire IID_IAnimation2, unable to continue");
            return false;
        }
        return true;
    }

    public DeformableObject? Create(DeformPartDesc[] parts, IDeformableEventHandler? handler = null, nint userData = 0)
    {
        if (parts.Length == 0)
        {
            return null;
        }

        DeformableObject deformable = new(this, engine!, animation!);
        if (deformable.Create(parts, handler, userData))
        {
            return deformable;
        }

        deformable.Destroy();
        return null;
    }

    public void Destroy(DeformableObject? deformable) => deformable?.Destroy();

    internal DeformableMesh? CreateMesh(SkeletonInstance skeleton, FileSystem file, string name, bool dynamic)
    {
        uint id = PartName.Of(name).Crc;
        if (meshes.TryGetValue(id, out DeformableMesh? cached))
        {
            cached.AddReference();
            return cached;
        }

        DeformableMesh? result = null;

        DeformablePartArchetype archetype = new(this, name);
        if (archetype.Load(skeleton, file))
        {
            archetype.Dynamic = dynamic;
            result = archetype;
        }
        else
        {
            int index = engine!.CreateArchetype(PartName.Of(name), file);
            if (index != SceneEngine.InvalidIndex)
            {
                object? part = engine.QueryArchetypeInterface(index, "IVMeshLibrary");
                if (part == null)
                {
                    engine.ReleaseArchetype(index);
                }
                else
                {
                    result = new RigidMesh(this, engine, name, index, part);
                }
            }
        }

        if (result == null)
        {
            Log.Warning($"Deformable: Could not load mesh {name}");
            return null;
        }

        meshes[id] = result;
        return result;
    }

    internal void RemoveMesh(uint id) => meshes.Remove(id);

    public bool CreateArchetype(int archetype, FileSystem files) => false;

    public void DestroyArchetype(int archetype)
    {
    }

    public object? QueryArchetypeInterface(int archetype, string interfaceName) => null;

    public bool CreateInstance(int instance, int archetype) => CreateInstanceCallback?.Invoke(instance, archetype) ?? false;

    public void DestroyInstance(int instance)
    {
    }

    public void UpdateInstance(int instance, float dt)
    {
    }

    public object? QueryInstanceInterface(int instance, string interfaceName) => null;
}
