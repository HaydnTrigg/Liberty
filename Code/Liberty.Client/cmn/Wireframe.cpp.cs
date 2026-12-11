
namespace Liberty.Client;
using static Liberty.Client.Wireframe_cpp;
using RenderFlags = global::Liberty.Rendering.Meshes.RenderFlags;

public partial struct DepthStates : global::System.IDisposable
{
    public DepthStates()
    {
    }

    public DepthStates(bool depth_test)
    {
        RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.ZFunction, out zfunc);
        RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, out zwrite);
        if (depth_test)
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        }
        else
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        }
    }

    public void Destruct()
    {
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, zfunc);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, zwrite);
    }

    public void Dispose() => Destruct();

    public uint zfunc = 0;
    public uint zwrite = 0;
}

public static partial class Globals
{
    public static int Wireframe_DrawSolid(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in RGBA color, bool depth_test, float scale, bool ownTexture, RenderFlags flags)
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

        using DepthStates states = new DepthStates(depth_test);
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

    public static void Wireframe_Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in RGBA color, bool depth_test, float scale, RenderFlags flags)
    {
        flags |= RenderFlags.NoVertexBuffer | RenderFlags.DontCullFaces;
        if (!children)
        {
            flags |= RenderFlags.DontRenderChildren;
        }
        DrawAppearance(camera, instance, 1, flags, color, depth_test, scale);
    }

    public static void Wireframe_DrawHiddenLine(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in RGBA color, float scale, RenderFlags flags)
    {
        RGBA black = new RGBA(0, 0, 0, 0);
        Wireframe_DrawSolid(camera, instance, children, black, false, scale, false, flags);
        flags |= RenderFlags.NoVertexBuffer | RenderFlags.DontCullFrustum;
        if (!children)
        {
            flags |= RenderFlags.DontRenderChildren;
        }
        DrawAppearance(camera, instance, 1, flags, color, true, scale);
    }
}

internal static partial class Wireframe_cpp
{
    internal static bool GetAppearanceMaterial(int type, ref global::Liberty.Rendering.Materials.IMaterial? material)
    {
        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = RenderHost.Appearance;
        if (appearance != null)
        {
            return (material = appearance.GetMaterial((global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial)type)) != null;
        }
        return false;
    }

    internal static void SetColorOption(global::Liberty.Rendering.Materials.IMaterial? material, in RGBA color)
    {
        global::Liberty.Rendering.Materials.MaterialOptionValue value = default;
        value.Type = global::Liberty.Rendering.Materials.MaterialOptionType.Float4;
        value.Floats.X = (float)(color.r * (1.0 / 255.0));
        value.Floats.Y = (float)(color.g * (1.0 / 255.0));
        value.Floats.Z = (float)(color.b * (1.0 / 255.0));
        value.Floats.W = (float)(color.a * (1.0 / 255.0));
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

    internal static void DrawAppearance(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, int type, RenderFlags flags, in RGBA color, bool depth_test, float scale)
    {
        if (!ConfigOptionOn(CONFIG_SHIP_WIRES) || instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        global::Liberty.Rendering.Materials.IMaterial? material = null;
        if (!GetAppearanceMaterial(type, ref material))
        {
            return;
        }

        using DepthStates states = new DepthStates(depth_test);
        SetColorOption(material, color);
        DrawScaled(camera, instance, scale, flags, material);
    }
}
