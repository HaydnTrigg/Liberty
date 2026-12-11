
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
                EngineHost.Engine.ReleaseArchetype(entry.archetype);
                entry.archetype = -1;
            }
            MaterialLib_Release(ref entry.model_materials);
        }
        entries.Clear();
    }

    public void load(string? file)
    {
        int archetype = EngineHost.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.Of(file));
        if (archetype != -1)
        {
            foreach (var entry in entries)
            {
                if (entry.Equal(archetype))
                {
                    EngineHost.Engine.ReleaseArchetype(archetype);
                    return;
                }
            }
            entries.Add(new ModelCacheEntry(archetype));
            return;
        }

        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        try
        {
            var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);
            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(desc, out fs) != global::Liberty.Files.FileSystems.GenResult.Ok)
                return;

            MaterialLibEntry? model_materials = MaterialLib_LoadFrom(fs, file, true, -1);
            int loaded = -1;
            global::Liberty.Engine.Scene.Animation.ScriptSet? scripts = null;
            if (!Archetype.Load(fs, ref loaded, ref scripts))
                return;
            archetype = loaded;

            add(archetype);
            foreach (var entry in entries)
            {
                if (entry.Equal(archetype))
                {
                    entry.model_materials = model_materials;
                }
            }
        }
        finally
        {
            fs?.Release();
        }
    }
}

public partial class Object3D
{
    public static void set_part_color(int part, object? color)
    {
        EngineHost.Engine.SetUserObject(part, color);
    }

    public bool load(string? file, string? materials, bool cache)
    {
        int archetype = EngineHost.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.Of(file));
        if (archetype != -1)
        {
            create_colored(archetype);
            EngineHost.Engine.ReleaseArchetype(archetype);
            return is_valid();
        }

        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        try
        {
            var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);
            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(desc, out fs) == global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                load_materials(file, materials);
                int loaded = -1;
                if (Archetype.Load(fs, ref loaded, ref anim))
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
                        EngineHost.Engine.ReleaseArchetype(archetype);
                    }
                }
            }

            return is_valid();
        }
        finally
        {
            fs?.Release();
        }
    }

    public new void release()
    {
        anim = null;
        if (is_valid())
            base.release();
    }

    protected override void Destruct()
    {
        release();
        base.Destruct();
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, bool zTest, float scale, global::Liberty.Rendering.Meshes.RenderFlags flags)
    {
        if (zTest)
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        }
        else
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        }

        if (scale != 1.0f)
        {
            Transform modifier = Transform.Identity;
            modifier.Orientation.Scale(scale);
            RenderHost.Renderer.RenderInstance(camera!, instance, 1.0f, flags | global::Liberty.Rendering.Meshes.RenderFlags.LocalScale, modifier,
                null);
        }
        else
        {
            RenderHost.Renderer.RenderInstance(camera!, instance, 1.0f, flags, null, null);
        }
    }

    public bool get_bounding_box(global::System.Span<float> box)
    {
        if (instance == -1)
            return false;

        int archetype = EngineHost.Engine.GetInstanceArchetype(instance);
        RenderHost.Renderer.GetBoundingBox(archetype, 1.0f, box);
        EngineHost.Engine.ReleaseArchetype(archetype);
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
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        @object.draw(interfaceCamera, false, 1.0f, 0);
    }

    public void create(Win3D? parent, string? file, string? materials)
    {
        if (@object.load(file, materials, false))
            setup(parent, 0);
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
        if (!ConfigOptionOn(CONFIG_INTERFACE) || !ConfigOptionOn(CONFIG_NEURONET))
            return;

        if (visible)
        {
            @object.draw(interfaceCamera, false, 1.0f, 0);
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
        EngineHost.Engine.GetInstanceBoundingSphere(@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center += EngineHost.Engine.GetPosition(@object.get_instance());

        return get_projected_bounding_box(interfaceCamera, center, radius, ref rect);
    }
}
