using System.Diagnostics.CodeAnalysis;
using RenderOptions = global::Liberty.Rendering.Meshes.RenderOptions;

namespace Liberty.Client.Common;

public static class Wireframe
{
    public static global::Liberty.Engine.Cameras.Visibility DrawSolid(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in Rgba color, bool depthTest, float scale, bool ownTexture)
    {
        if (instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }

        global::Liberty.Rendering.Materials.IMaterial? material = null;
        if (!GetAppearanceMaterial(global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.Colorize, ref material))
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }

        using DepthStates states = new DepthStates(depthTest);
        SetColorOption(material, color);

        global::Liberty.Rendering.Materials.MaterialOptionValue option = default;
        option.Type = global::Liberty.Rendering.Materials.MaterialOptionType.UInt32;
        option.UInt = ownTexture ? 1u : 0u;
        material.SetOptionValue(10, option);

        return DrawScaled(Require(camera), instance, scale, new RenderOptions { SkipCulling = true, SkipChildren = !children }, material);
    }

    public static void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in Rgba color, bool depthTest, float scale)
    {
        DrawAppearance(camera, instance, global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.Wire, new RenderOptions { NoVertexBuffer = true, SkipChildren = !children }, color, depthTest, scale);
    }

    public static void DrawHiddenLine(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in Rgba color, float scale)
    {
        Rgba black = new Rgba(0, 0, 0, 0);
        DrawSolid(camera, instance, children, black, false, scale, false);
        RenderOptions options = new() { NoVertexBuffer = true, SkipCulling = true, SkipChildren = !children };
        DrawAppearance(camera, instance, global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.Wire, options, color, true, scale);
    }

    internal static bool GetAppearanceMaterial(global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial kind, [NotNullWhen(true)] ref global::Liberty.Rendering.Materials.IMaterial? material)
    {
        global::Liberty.Rendering.Materials.Appearance.AppearanceRenderer? appearance = RenderHost.Appearance;
        if (appearance != null)
        {
            return (material = appearance.GetMaterial(kind)) != null;
        }
        return false;
    }

    internal static void SetColorOption(global::Liberty.Rendering.Materials.IMaterial material, in Rgba color)
    {
        global::Liberty.Rendering.Materials.MaterialOptionValue value = default;
        value.Type = global::Liberty.Rendering.Materials.MaterialOptionType.Float4;
        value.Floats.X = (float)(color.R * (1.0 / 255.0));
        value.Floats.Y = (float)(color.G * (1.0 / 255.0));
        value.Floats.Z = (float)(color.B * (1.0 / 255.0));
        value.Floats.W = (float)(color.A * (1.0 / 255.0));
        material.SetOptionValue(0, value);
    }

    internal static global::Liberty.Engine.Cameras.Visibility DrawScaled(global::Liberty.Engine.Cameras.IRenderCamera camera, int instance, float scale, RenderOptions options, global::Liberty.Rendering.Materials.IMaterial? material)
    {
        if (scale != 1.0f)
        {
            Transform transform = Transform.Identity;
            transform.Orientation.Scale(scale);
            return RenderHost.Renderer.RenderInstance(camera, instance, 1.0f, options with { LocalScale = true }, transform, material);
        }
        return RenderHost.Renderer.RenderInstance(camera, instance, 1.0f, options, null, material);
    }

    internal static void DrawAppearance(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial kind, RenderOptions options, in Rgba color, bool depthTest, float scale)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.ShipWires) || instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        global::Liberty.Rendering.Materials.IMaterial? material = null;
        if (!GetAppearanceMaterial(kind, ref material))
        {
            return;
        }

        using DepthStates states = new DepthStates(depthTest);
        SetColorOption(material, color);
        DrawScaled(Require(camera), instance, scale, options, material);
    }
}
