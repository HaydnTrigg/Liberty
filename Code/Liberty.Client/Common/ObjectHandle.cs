using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Files.Utf;
using Liberty.Rendering.Meshes;

namespace Liberty.Client.Common;

public class ObjectHandle
{
    public EngineInstance? Instance;

    public ModelLibraries? ModelMaterials;

    public ModelLibraries? ExtraMaterials;

    public virtual void Delete()
    {
    }

    [MemberNotNullWhen(true, nameof(Instance))]
    public bool IsValid() => Instance != null;

    public bool Create(EngineArchetype? archetype)
    {
        if (IsValid())
        {
            Unload();
        }

        Instance = EngineHost.Engine.CreateInstance(archetype, null);
        return IsValid();
    }

    public bool LoadModel(string? file, string? materials)
    {
        using UtfArchive? archive = DataFolder.OpenArchive(file);
        if (archive == null)
        {
            return false;
        }

        LoadMaterials(file, materials);

        bool result = Archetype.Load(file, archive.Root, out ArchetypeLease? archetype);
        if (result)
        {
            Create(archetype?.Archetype);
            archetype?.Dispose();
        }
        return result;
    }

    public void LoadMaterials(string? file, string? materials)
    {
        if (file != null)
        {
            ModelMaterials = ModelLibraryRegister.Load(file, true, -1);
        }

        if (materials != null)
        {
            this.ExtraMaterials = ModelLibraryRegister.Load(materials, true, -1);
        }
    }

    public void Unload()
    {
        if (Instance != null)
        {
            Instance?.Destroy();
        }

        Instance = null;

        ModelLibraryRegister.Release(ref ModelMaterials);
        ModelLibraryRegister.Release(ref ExtraMaterials);
    }

    public Vector GetPosition() => EngineInstance.Live(Instance)?.Position ?? default;

    public void SetPosition(in Vector position) => EngineInstance.Live(Instance)?.Position = position;

    public Matrix3 GetOrientation() => EngineInstance.Live(Instance)?.Orientation ?? Matrix3.Identity;

    public void SetOrientation(in Matrix3 orientation) => EngineInstance.Live(Instance)?.Orientation = orientation;

    public Transform GetTransform() => EngineInstance.Live(Instance)?.Transform ?? Transform.Identity;

    public void SetTransform(in Transform transform) => EngineInstance.Live(Instance)?.Transform = transform;

    public void UpdateInstance() => Instance?.UpdateJoints();

    public float GetBoundingSphere(ref Vector center)
    {
        float radius = -1.0f;
        center = default;
        EngineInstance? instance = EngineInstance.Live(Instance);
        instance?.GetBoundingSphere(out radius, out center);
        center = (instance?.Transform ?? Transform.Identity) * center;
        return radius;
    }

    public void DrawInstance(IRenderCamera camera, bool skipCulling = false) =>
        RenderHost.Renderer.RenderInstance(camera, Instance, 1.0f, new RenderOptions { SkipCulling = skipCulling }, null, null);
}
