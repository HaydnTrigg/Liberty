using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Materials.Appearance;
using Liberty.Rendering.Materials.Freelancer;
using RenderOptions = global::Liberty.Rendering.Meshes.RenderOptions;

namespace Liberty.Client.Common;

public static class Wireframe
{
    public static Visibility DrawSolid(IRenderCamera? camera, EngineInstance? instance, bool children, in Rgba color, bool depthTest, float scale, bool ownTexture)
    {
        if (instance == null)
        {
            return Visibility.NotVisible;
        }

        MaterialBase? material = null;
        if (!GetAppearanceMaterial(AppearanceMaterial.Colorize, ref material))
        {
            return Visibility.NotVisible;
        }

        using DepthStates states = new DepthStates(depthTest);
        SetColor(material, color);
        if (material is ColorizeMaterial colorize)
        {
            colorize.UsesOwnTexture = ownTexture;
        }

        return DrawScaled(Require(camera), instance, scale, new RenderOptions { SkipCulling = true, SkipChildren = !children }, material);
    }

    public static void Draw(IRenderCamera? camera, EngineInstance? instance, bool children, in Rgba color, bool depthTest, float scale) =>
        DrawAppearance(camera, instance, AppearanceMaterial.Wire, new RenderOptions { NoVertexBuffer = true, SkipChildren = !children }, color, depthTest, scale);

    public static void DrawHiddenLine(IRenderCamera? camera, EngineInstance? instance, bool children, in Rgba color, float scale)
    {
        Rgba black = new Rgba(0, 0, 0, 0);
        DrawSolid(camera, instance, children, black, false, scale, false);
        RenderOptions options = new() { NoVertexBuffer = true, SkipCulling = true, SkipChildren = !children };
        DrawAppearance(camera, instance, AppearanceMaterial.Wire, options, color, true, scale);
    }

    internal static bool GetAppearanceMaterial(AppearanceMaterial kind, [NotNullWhen(true)] ref MaterialBase? material)
    {
        if (RenderHost.Appearance is { } appearance)
        {
            return (material = appearance.GetMaterial(kind)) != null;
        }
        return false;
    }

    internal static void SetColor(MaterialBase material, in Rgba color)
    {
        Vector4 value = new((float)(color.R * (1.0 / 255.0)), (float)(color.G * (1.0 / 255.0)), (float)(color.B * (1.0 / 255.0)),
            (float)(color.A * (1.0 / 255.0)));
        if (material is ColorizeMaterial colorize)
        {
            colorize.Color = value;
        }
        else if (material is WireMaterialBase wire)
        {
            wire.Color = value;
        }
    }

    internal static Visibility DrawScaled(IRenderCamera camera, EngineInstance? instance, float scale, RenderOptions options, MaterialBase? material)
    {
        if (scale != 1.0f)
        {
            Transform transform = Transform.Identity;
            transform.Orientation.Scale(scale);
            return RenderHost.Renderer.RenderInstance(camera, instance, 1.0f, options with { LocalScale = true }, transform, material);
        }
        return RenderHost.Renderer.RenderInstance(camera, instance, 1.0f, options, null, material);
    }

    internal static void DrawAppearance(IRenderCamera? camera, EngineInstance? instance, AppearanceMaterial kind, RenderOptions options, in Rgba color, bool depthTest, float scale)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.ShipWires) || instance == null)
        {
            return;
        }

        MaterialBase? material = null;
        if (!GetAppearanceMaterial(kind, ref material))
        {
            return;
        }

        using DepthStates states = new DepthStates(depthTest);
        SetColor(material, color);
        DrawScaled(Require(camera), instance, scale, options, material);
    }
}
