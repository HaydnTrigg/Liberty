namespace Liberty.Client.Common;

public class ObjectHandle
{
    public int Instance;

    public ModelLibraries? ModelMaterials;

    public ModelLibraries? ExtraMaterials;

    public ObjectHandle()
    {
        Instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        ModelMaterials = null;
        ExtraMaterials = null;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public bool IsValid()
    {
        return Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
    }

    public bool Create(int archetype)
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
        bool result = false;
        global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
        try
        {
            var description = new global::Liberty.Files.FileSystems.OpenDescription(file);

            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(description, out fileSystem) == global::Liberty.Files.FileSystems.GeneralResult.Ok)
            {
                LoadMaterials(file, materials);

                int archetype = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
                result = Archetype.Load(fileSystem, ref archetype);
                if (result)
                {
                    Create(archetype);
                    EngineHost.Engine.ReleaseArchetype(archetype);
                }
            }

            return result;
        }
        finally
        {
            fileSystem?.Release();
        }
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
        if (Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            EngineHost.Engine.DestroyInstance(Instance);
        }

        Instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;

        ModelLibraryRegister.Release(ref ModelMaterials);
        ModelLibraryRegister.Release(ref ExtraMaterials);
    }

    public Vector GetPosition()
    {
        return EngineHost.Engine.GetPosition(Instance);
    }

    public void SetPosition(in Vector position)
    {
        EngineHost.Engine.SetPosition(Instance, position);
    }

    public Matrix3 GetOrientation()
    {
        return EngineHost.Engine.GetOrientation(Instance);
    }

    public void SetOrientation(in Matrix3 orientation)
    {
        EngineHost.Engine.SetOrientation(Instance, orientation);
    }

    public Transform GetTransform()
    {
        return EngineHost.Engine.GetTransform(Instance);
    }

    public void SetTransform(in Transform transform)
    {
        EngineHost.Engine.SetTransform(Instance, transform);
    }

    public void UpdateInstance()
    {
        EngineHost.Engine.UpdateInstance(Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
    }

    public float GetBoundingSphere(ref Vector center)
    {
        float radius = 0.0f;
        EngineHost.Engine.GetInstanceBoundingSphere(Instance, global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center = EngineHost.Engine.GetTransform(Instance) * center;
        return radius;
    }

    public void DrawInstance(global::Liberty.Engine.Cameras.IRenderCamera? camera, global::Liberty.Rendering.Meshes.RenderFlags flags)
    {
        RenderHost.Renderer.RenderInstance(camera!, Instance, 1.0f, flags, null, null);
    }
}
