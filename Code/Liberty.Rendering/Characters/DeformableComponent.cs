using System;
using System.Collections.Generic;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.Profile;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Characters;

public sealed class DeformableComponent(ProfileSection section, SceneEngine engine, RenderManager renderer, RenderPipeline pipeline, MaterialLibrary materials)
    : IEngineComponent
{
    private readonly Dictionary<uint, DeformableMesh> _meshes = [];

    public float DeformPeriod { get; } = section.GetUnsigned("DeformRate", 0) is uint rate and not 0 ? 1.0f / rate : 0;

    internal SceneEngine Engine => engine;

    internal RenderManager Renderer => renderer;

    internal RenderPipeline Pipeline => pipeline;

    internal MaterialLibrary Materials => materials;

    internal Func<EngineInstance, bool>? CreateInstanceCallback { get; set; }

    public DeformableObject? Create(DeformPartDescription[] parts)
    {
        if (parts.Length == 0)
        {
            return null;
        }

        DeformableObject deformable = new(this, Engine, Engine.Animation);
        if (deformable.Create(parts))
        {
            return deformable;
        }

        deformable.Destroy();
        return null;
    }

    public void Destroy(DeformableObject? deformable) => deformable?.Destroy();

    internal DeformableMesh? CreateMesh(SkeletonInstance skeleton, UtfEntry mesh, string name, bool dynamic)
    {
        uint id = PartName.FromName(name).Crc;
        if (_meshes.TryGetValue(id, out DeformableMesh? cached))
        {
            cached.AddReference();
            return cached;
        }

        DeformableMesh? result = null;

        DeformablePartArchetype archetype = new(this, name);
        if (archetype.Load(skeleton, mesh))
        {
            archetype.Dynamic = dynamic;
            result = archetype;
        }
        else
        {
            ArchetypeLease? loaded = Engine.CreateArchetype(PartName.FromName(name), mesh);
            if (loaded != null)
            {
                if (renderer.Part(loaded.Archetype) is VMeshPart)
                {
                    result = new RigidMesh(this, name, loaded);
                }
                else
                {
                    loaded.Dispose();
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

    public void CreateInstance(EngineInstance instance) => CreateInstanceCallback?.Invoke(instance);
}
