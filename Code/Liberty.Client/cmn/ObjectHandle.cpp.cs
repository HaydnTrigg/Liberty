
namespace Liberty.Client;
using static Liberty.Client.ObjectHandle_cpp;

public partial class ObjectHandle
{
    public ObjectHandle()
    {
        instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        model_materials = null;
        materials = null;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public bool is_valid()
    {
        return instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
    }

    public bool create(int archetype)
    {
        if (is_valid())
        {
            release();
        }

        instance = EngineHost.Engine.CreateInstance(archetype, null);
        return is_valid();
    }

    public bool load(string? file, string? materials)
    {
        bool result = false;
        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        try
        {
            var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);

            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(desc, out fs) == global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                load_materials(file, materials);

                int archetype = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
                result = Archetype.Load(fs, ref archetype);
                if (result)
                {
                    create(archetype);
                    EngineHost.Engine.ReleaseArchetype(archetype);
                }
            }

            return result;
        }
        finally
        {
            fs?.Release();
        }
    }

    public void load_materials(string? file, string? materials)
    {
        if (file != null)
        {
            model_materials = MaterialLib_Load(file, true, -1);
        }

        if (materials != null)
        {
            this.materials = MaterialLib_Load(materials, true, -1);
        }
    }

    public void release()
    {
        if (instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            EngineHost.Engine.DestroyInstance(instance);
        }

        instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;

        MaterialLib_Release(ref model_materials);
        MaterialLib_Release(ref materials);
    }

    public Vector get_position()
    {
        return EngineHost.Engine.GetPosition(instance);
    }

    public void set_position(in Vector position)
    {
        EngineHost.Engine.SetPosition(instance, position);
    }

    public Matrix3 get_orientation()
    {
        return EngineHost.Engine.GetOrientation(instance);
    }

    public void set_orientation(in Matrix3 orientation)
    {
        EngineHost.Engine.SetOrientation(instance, orientation);
    }

    public Transform get_transform()
    {
        return EngineHost.Engine.GetTransform(instance);
    }

    public void set_transform(in Transform transform)
    {
        EngineHost.Engine.SetTransform(instance, transform);
    }

    public void update()
    {
        EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
    }

    public float get_bounding_sphere(ref Vector center)
    {
        float radius = 0.0f;
        EngineHost.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center = EngineHost.Engine.GetTransform(instance) * center;
        return radius;
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, global::Liberty.Rendering.Meshes.RenderFlags flags)
    {
        RenderHost.Renderer.RenderInstance(camera!, instance, 1.0f, flags, null, null);
    }
}

internal static partial class ObjectHandle_cpp
{
}
