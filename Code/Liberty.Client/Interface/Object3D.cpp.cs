
namespace Liberty.Client;
using static Liberty.Client.Object3D_cpp;

public partial class ModelCache
{
    public void release()
    {
        foreach (var entry in entries)
        {
            if (entry.archetype != -1)
            {
                DALib.Engine.ReleaseArchetype(entry.archetype);
                entry.archetype = -1;
            }
            MaterialLib_Release(ref entry.model_materials);
            MaterialLib_Release(ref entry.materials);
        }
        entries.clear();
    }

    public bool load(string? file, string? materials)
    {
        int archetype = DALib.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.Of(file));
        if (archetype != -1)
        {
            foreach (var entry in entries)
            {
                if (entry.Equal(archetype))
                {
                    DALib.Engine.ReleaseArchetype(archetype);
                    return true;
                }
            }
            entries.push_back(new ModelCacheEntry(archetype));
            return true;
        }

        using ComPtr<global::Liberty.Files.FileSystems.FileSystem> fs = new();
        var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);
        if (DALib.Data!.CreateInstance(desc, out fs.Out()) != global::Liberty.Files.FileSystems.GenResult.Ok)
            return false;

        MaterialLibEntry? model_materials = MaterialLib_LoadFrom(fs.ptr, file, true, -1);
        MaterialLibEntry? library = MaterialLib_Load(materials, true, -1);

        int loaded = -1;
        global::Liberty.Engine.Scene.Animation.ScriptSet? scripts = null;
        if (!Archetype.Load(fs.ptr, ref loaded, ref scripts))
            return false;
        archetype = loaded;

        add(archetype);
        foreach (var entry in entries)
        {
            if (entry.Equal(archetype))
            {
                entry.model_materials = model_materials;
                entry.materials = library;
            }
        }
        return true;
    }
}

public partial class Object3D
{
    public static void set_part_color(int part, object? color)
    {
        DALib.Engine.SetUserObject(part, color);
    }

    public bool load(string? file, string? materials, bool cache)
    {
        int archetype = DALib.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.Of(file));
        if (archetype != -1)
        {
            create_colored(archetype);
            DALib.Engine.ReleaseArchetype(archetype);
            return is_valid();
        }

        using ComPtr<global::Liberty.Files.FileSystems.FileSystem> fs = new();
        var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);
        if (DALib.Data!.CreateInstance(desc, out fs.Out()) == global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            load_materials(file, materials);
            int loaded = -1;
            if (Archetype.Load(fs.ptr, ref loaded, ref anim))
            {
                archetype = loaded;
                if (cache)
                {
                    modelCache.add(archetype);
                    create_colored(archetype);
                }
                else
                {
                    create_colored(archetype);
                    DALib.Engine.ReleaseArchetype(archetype);
                }
            }
        }

        return is_valid();
    }

    public new void release()
    {
        if (anim != null)
        {
            DALib.Anim.ReleaseScriptSetArchetype(anim);
            anim = null;
        }
        if (is_valid())
            base.release();
    }

    protected override void Destruct()
    {
        release();
        base.Destruct();
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, bool zTest, float scale, uint flags)
    {
        if (zTest)
        {
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        }
        else
        {
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        }

        if (scale != 1.0f)
        {
            Transform modifier = Transform.Identity;
            modifier.Orientation.Scale(scale);
            ClientDALib.Renderer!.RenderInstance(camera!, instance, 1.0f, flags | global::Liberty.Rendering.Meshes.RenderFlags.TranslateFirst | global::Liberty.Rendering.Meshes.RenderFlags.TransformLocal, modifier,
                null);
        }
        else
        {
            ClientDALib.Renderer!.RenderInstance(camera!, instance, 1.0f, flags, null, null);
        }
    }

    public bool get_bounding_box(global::System.Span<float> box)
    {
        if (instance == -1)
            return false;

        int archetype = DALib.Engine.GetInstanceArchetype(instance);
        ClientDALib.Renderer!.GetBoundingBox(archetype, 1.0f, box);
        DALib.Engine.ReleaseArchetype(archetype);
        return true;
    }
}

public partial class WinObject
{
    public override void draw()
    {
        if (!visible)
            return;

        base.draw();
        if (!noMesh)
        {
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
            @object.draw(interfaceCamera, false, 1.0f, 0);
        }
        if (wire)
            Wireframe_Draw(interfaceCamera, @object.get_instance(), true, wireColor, !noMesh, 1.0f, 0);
    }

    public bool create(Win3D? parent, string? file, string? materials)
    {
        if (@object.load(file, materials, false))
            return setup(parent, 0);
        return false;
    }
}

public partial class WinButton
{
    public override bool hit_test(in Vector mouse)
    {
        global::Liberty.Engine.Cameras.ViewPane rect = new();
        if (!GetScreenRect(@object, ref rect))
            return false;

        float x = (float)MousePosition.X;
        float y = (float)MousePosition.Y;
        return x >= rect.X0 && x <= rect.X1 && y >= rect.Y0 && y <= rect.Y1;
    }

    public override void update()
    {
        float step = (float)Timing_GetDelta();
        if (speed > 0.0f)
        {
            step *= speed;
            if (mouseOver)
            {
                angle += step;
            }
            else if (angle > 180.0f)
            {
                angle += step * 2.0f;
                if (angle > 359.0f)
                    angle = 0.0f;
            }
            else
            {
                angle -= step * 2.0f;
                if (angle < 1.0f)
                    angle = 0.0f;
            }
        }

        if (angle >= 360.0f)
            angle -= 360.0f;
        else if (angle <= -360.0f)
            angle += 360.0f;

        transform = new Transform(@base.Orientation * RotateMatrix(new Vector(0.0f, angle, 0.0f)), @base.Translation);
        @object.set_transform(transform);
        @object.update();

        update_Own();
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_NEURONET) == 0)
            return;

        if (visible)
        {
            @object.draw(interfaceCamera, false, 1.0f, 0);
            if (wire)
                Wireframe_Draw(interfaceCamera, @object.get_instance(), true, wireColor, true, 1.0f, 0);
        }
        if (child != null)
            draw_Own();
    }
}

internal static partial class Object3D_cpp
{
    internal static bool GetScreenRect(Object3D @object, ref global::Liberty.Engine.Cameras.ViewPane rect)
    {
        if (!@object.is_valid())
            return false;

        float radius;
        Vector center;
        DALib.Engine.GetInstanceBoundingSphere(@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center += DALib.Engine.GetPosition(@object.get_instance());

        float depth = 0;
        return get_projected_bounding_box(interfaceCamera, center, radius, ref rect, ref depth) != 0;
    }
}
