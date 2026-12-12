using RenderFlags = global::Liberty.Rendering.Meshes.RenderFlags;

namespace Liberty.Client.Common;

public static class Wireframe
{
    public static int DrawSolid(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in Rgba color, bool depthTest, float scale, bool ownTexture, RenderFlags flags)
    {
        if (instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return 1;
        }

        global::Liberty.Rendering.Materials.IMaterial? material = null;
        if (!GetAppearanceMaterial(0, ref material))
        {
            return 1;
        }

        using DepthStates states = new DepthStates(depthTest);
        SetColorOption(material, color);

        global::Liberty.Rendering.Materials.MaterialOptionValue option = default;
        option.Type = global::Liberty.Rendering.Materials.MaterialOptionType.UInt32;
        option.UInt = ownTexture ? 1u : 0u;
        material!.SetOptionValue(10, option);

        flags |= RenderFlags.DontCullFrustum;
        if (!children)
        {
            flags |= RenderFlags.DontRenderChildren;
        }
        return DrawScaled(camera, instance, scale, flags, material);
    }

    public static void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in Rgba color, bool depthTest, float scale, RenderFlags flags)
    {
        flags |= RenderFlags.NoVertexBuffer | RenderFlags.DontCullFaces;
        if (!children)
        {
            flags |= RenderFlags.DontRenderChildren;
        }
        DrawAppearance(camera, instance, 1, flags, color, depthTest, scale);
    }

    public static void DrawHiddenLine(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in Rgba color, float scale, RenderFlags flags)
    {
        Rgba black = new Rgba(0, 0, 0, 0);
        DrawSolid(camera, instance, children, black, false, scale, false, flags);
        flags |= RenderFlags.NoVertexBuffer | RenderFlags.DontCullFrustum;
        if (!children)
        {
            flags |= RenderFlags.DontRenderChildren;
        }
        DrawAppearance(camera, instance, 1, flags, color, true, scale);
    }

    internal static bool GetAppearanceMaterial(int kind, ref global::Liberty.Rendering.Materials.IMaterial? material)
    {
        global::Liberty.Rendering.Materials.Appearance.AppearanceRenderer? appearance = RenderHost.Appearance;
        if (appearance != null)
        {
            return (material = appearance.GetMaterial((global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial)kind)) != null;
        }
        return false;
    }

    internal static void SetColorOption(global::Liberty.Rendering.Materials.IMaterial? material, in Rgba color)
    {
        global::Liberty.Rendering.Materials.MaterialOptionValue value = default;
        value.Type = global::Liberty.Rendering.Materials.MaterialOptionType.Float4;
        value.Floats.X = (float)(color.R * (1.0 / 255.0));
        value.Floats.Y = (float)(color.G * (1.0 / 255.0));
        value.Floats.Z = (float)(color.B * (1.0 / 255.0));
        value.Floats.W = (float)(color.A * (1.0 / 255.0));
        material!.SetOptionValue(0, value);
    }

    internal static int DrawScaled(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, float scale, RenderFlags flags, global::Liberty.Rendering.Materials.IMaterial? material)
    {
        if (scale != 1.0f)
        {
            Transform transform = Transform.Identity;
            transform.Orientation.Scale(scale);
            return (int)RenderHost.Renderer.RenderInstance(camera!, instance, 1.0f, flags | RenderFlags.LocalScale, transform, material);
        }
        return (int)RenderHost.Renderer.RenderInstance(camera!, instance, 1.0f, flags, null, material);
    }

    internal static void DrawAppearance(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, int kind, RenderFlags flags, in Rgba color, bool depthTest, float scale)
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
        DrawScaled(camera, instance, scale, flags, material);
    }
}
