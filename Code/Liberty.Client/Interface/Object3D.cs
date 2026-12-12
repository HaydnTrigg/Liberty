using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class Object3D : ObjectHandle
{
    public Object3D()
    {
        AnimationScripts = null;
    }

    public int GetInstance()
    {
        return Instance;
    }

    public void CreateColored(int archetype)
    {
        if (Create(archetype))
            CompoundInstances.ForEach(Instance, SetPartColor, Color);
    }

    public void SetColor(in Rgba color)
    {
        Color.R = color.R * (1.0f / 255.0f);
        Color.G = color.G * (1.0f / 255.0f);
        Color.B = color.B * (1.0f / 255.0f);
        Color.Alpha = color.A * (1.0f / 255.0f);
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? AnimationScripts;

    public ObjectColor Color = new();

    public static void SetPartColor(int part, object? color)
    {
        EngineHost.Engine.SetUserObject(part, color);
    }

    public bool Load(string? file, string? materials, bool cache)
    {
        int archetype = EngineHost.Engine.GetArchetypeByName(global::Liberty.Engine.Scene.PartName.FromName(file));
        if (archetype != -1)
        {
            CreateColored(archetype);
            EngineHost.Engine.ReleaseArchetype(archetype);
            return IsValid();
        }

        global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
        try
        {
            var openDescription = new global::Liberty.Files.FileSystems.OpenDescription(file);
            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(openDescription, out fileSystem) == global::Liberty.Files.FileSystems.GeneralResult.Ok)
            {
                LoadMaterials(file, materials);
                int loaded = -1;
                if (Archetype.Load(fileSystem, ref loaded, ref AnimationScripts))
                {
                    archetype = loaded;
                    if (cache)
                    {
                        ModelCache.Instance.Add(archetype);
                        CreateColored(archetype);
                    }
                    else
                    {
                        CreateColored(archetype);
                        EngineHost.Engine.ReleaseArchetype(archetype);
                    }
                }
            }

            return IsValid();
        }
        finally
        {
            fileSystem?.Release();
        }
    }

    public new void Release()
    {
        AnimationScripts = null;
        if (IsValid())
            base.Unload();
    }

    protected override void Destruct()
    {
        Release();
        base.Destruct();
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, bool zTest, float scale, global::Liberty.Rendering.Meshes.RenderFlags flags)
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
            RenderHost.Renderer.RenderInstance(camera!, Instance, 1.0f, flags | global::Liberty.Rendering.Meshes.RenderFlags.LocalScale, modifier,
                null);
        }
        else
        {
            RenderHost.Renderer.RenderInstance(camera!, Instance, 1.0f, flags, null, null);
        }
    }

    public bool GetBoundingBox(global::System.Span<float> box)
    {
        if (Instance == -1)
            return false;

        int archetype = EngineHost.Engine.GetInstanceArchetype(Instance);
        RenderHost.Renderer.GetBoundingBox(archetype, 1.0f, box);
        EngineHost.Engine.ReleaseArchetype(archetype);
        return true;
    }
}
