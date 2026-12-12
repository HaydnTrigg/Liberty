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
    private readonly Dictionary<uint, DeformableMesh> _meshes = [];
    private SceneEngine? _engine;
    private AnimationComponent? _animation;

    public float DeformPeriod { get; } = section?.GetUnsigned("DeformRate", 0) is uint rate and not 0 ? 1.0f / rate : 0;

    internal SceneEngine? Engine => _engine;

    public IDeformableGraphics? Graphics { get; set; }

    internal Func<int, int, bool>? CreateInstanceCallback { get; set; }

    public bool Initialize(SceneEngine sceneEngine)
    {
        _engine = sceneEngine;
        _animation = sceneEngine.GetComponent<AnimationComponent>();
        if (_animation == null)
        {
            Log.Error("Deform: Initialize: Unable to acquire IID_IAnimation2, unable to continue");
            return false;
        }
        return true;
    }

    public DeformableObject? Create(DeformPartDescription[] parts)
    {
        if (parts.Length == 0)
        {
            return null;
        }

        DeformableObject deformable = new(this, _engine!, _animation!);
        if (deformable.Create(parts))
        {
            return deformable;
        }

        deformable.Destroy();
        return null;
    }

    public void Destroy(DeformableObject? deformable) => deformable?.Destroy();

    internal DeformableMesh? CreateMesh(SkeletonInstance skeleton, FileSystem file, string name, bool dynamic)
    {
        uint id = PartName.FromName(name).Crc;
        if (_meshes.TryGetValue(id, out DeformableMesh? cached))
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
            int index = _engine!.CreateArchetype(PartName.FromName(name), file);
            if (index != SceneEngine.InvalidIndex)
            {
                object? part = _engine.QueryArchetypeInterface(index, "IVMeshLibrary");
                if (part == null)
                {
                    _engine.ReleaseArchetype(index);
                }
                else
                {
                    result = new RigidMesh(this, _engine, name, index, part);
                }
            }
        }

        if (result == null)
        {
            Log.Warning($"Deformable: Could not load mesh {name}");
            return null;
        }

        _meshes[id] = result;
        return result;
    }

    internal void RemoveMesh(uint id) => _meshes.Remove(id);

    public void CreateArchetype(int archetype, FileSystem files)
    {
    }

    public void DestroyArchetype(int archetype)
    {
    }

    public object? QueryArchetypeInterface(int archetype, string interfaceName) => null;

    public void CreateInstance(int instance, int archetype)
    {
        CreateInstanceCallback?.Invoke(instance, archetype);
    }

    public void DestroyInstance(int instance)
    {
    }

    public void UpdateInstance(int instance, float seconds)
    {
    }
}
