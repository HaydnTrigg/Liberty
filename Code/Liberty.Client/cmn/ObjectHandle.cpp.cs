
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

        instance = DALib.Engine.CreateInstance(archetype, null);
        return is_valid();
    }

    public bool load(string? file, string? materials)
    {
        bool result = false;
        using ComPtr<global::Liberty.Files.FileSystems.FileSystem> fs = new();
        var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);

        if (DALib.Data!.CreateInstance(desc, out fs.Out()) == global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            load_materials(file, materials);

            int archetype = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            result = Archetype.Load(fs.ptr, ref archetype, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<global::Liberty.Engine.Scene.Animation.ScriptSet?>());
            if (result)
            {
                create(archetype);
                DALib.Engine.ReleaseArchetype(archetype);
            }
        }

        return result;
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
            DALib.Engine.DestroyInstance(instance);
        }

        instance = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;

        MaterialLib_Release(ref model_materials);
        MaterialLib_Release(ref materials);
    }

    public Vector get_position()
    {
        return DALib.Engine.GetPosition(instance);
    }

    public void set_position(in Vector position)
    {
        DALib.Engine.SetPosition(instance, position);
    }

    public Matrix3 get_orientation()
    {
        return DALib.Engine.GetOrientation(instance);
    }

    public void set_orientation(in Matrix3 orientation)
    {
        DALib.Engine.SetOrientation(instance, orientation);
    }

    public Transform get_transform()
    {
        return DALib.Engine.GetTransform(instance);
    }

    public void set_transform(in Transform transform)
    {
        DALib.Engine.SetTransform(instance, transform);
    }

    public void update()
    {
        DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
    }

    public float get_bounding_sphere(ref Vector center)
    {
        float radius = 0.0f;
        DALib.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center = DALib.Engine.GetTransform(instance) * center;
        return radius;
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, uint flags)
    {
        ClientDALib.Renderer!.RenderInstance(camera!, instance, 1.0f, flags, null, null);
    }
}

internal static partial class ObjectHandle_cpp
{
}
