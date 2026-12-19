using System;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Files;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Meshes;

namespace Liberty.Client.Interface;

public class Object3D : ObjectHandle
{
    public Object3D() => AnimationScripts = null;

    public void CreateColored(EngineArchetype? archetype)
    {
        if (!Create(archetype))
        {
            return;
        }
        if (Instance is not EngineInstance root)
        {
            return;
        }
        foreach (EngineInstance part in CompoundInstances.SelfAndParts(root))
        {
            part.ColorSource = Color;
        }
    }

    public void SetColor(in Rgba color)
    {
        Color.R = color.R * (1.0f / 255.0f);
        Color.G = color.G * (1.0f / 255.0f);
        Color.B = color.B * (1.0f / 255.0f);
        Color.Alpha = color.A * (1.0f / 255.0f);
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? AnimationScripts;

    public readonly ObjectColor Color = new();

    public bool Load(string? file, string? materials, bool cache)
    {
        if (EngineHost.Engine.FindArchetype(PartName.FromName(file)) is { } existing)
        {
            CreateColored(existing.Archetype);
            existing.Dispose();
            return IsValid();
        }

        using UtfArchive? archive = DataFolder.OpenArchive(file);
        if (archive != null)
        {
            LoadMaterials(file, materials);
            if (Archetype.Load(file, archive.Root, out ArchetypeLease? loaded, ref AnimationScripts))
            {
                if (cache)
                {
                    ModelCache.Instance.Add(loaded);
                    CreateColored(loaded?.Archetype);
                }
                else
                {
                    CreateColored(loaded?.Archetype);
                    loaded?.Dispose();
                }
            }
        }

        return IsValid();
    }

    public new void Release()
    {
        AnimationScripts = null;
        if (IsValid())
            base.Unload();
    }

    public override void Delete()
    {
        Release();
        base.Delete();
    }

    public void Draw(IRenderCamera camera, bool zTest, float scale)
    {
        if (zTest)
        {
            RenderHost.Pipeline.States.ZFunction = CompareFunction.LessEqual;
            RenderHost.Pipeline.States.ZWriteEnable = false;
        }
        else
        {
            RenderHost.Pipeline.States.ZFunction = CompareFunction.Always;
            RenderHost.Pipeline.States.ZWriteEnable = true;
        }

        if (scale != 1.0f)
        {
            Transform modifier = Transform.Identity;
            modifier.Orientation.Scale(scale);
            RenderHost.Renderer.RenderInstance(camera, Instance, 1.0f, new RenderOptions { LocalScale = true }, modifier,
                null);
        }
        else
        {
            RenderHost.Renderer.RenderInstance(camera, Instance, 1.0f, default, null, null);
        }
    }

    public bool GetBoundingBox(Span<float> box)
    {
        if (Instance == null)
            return false;

        RenderHost.Renderer.GetBoundingBox(Instance.Archetype, 1.0f, box);
        return true;
    }
}
