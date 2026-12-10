
namespace Liberty.Client;
using static Liberty.Client.Wireframe_cpp;

public partial struct DepthStates : global::System.IDisposable
{
    public DepthStates()
    {
    }

    public DepthStates(bool depth_test)
    {
        ClientDALib.Pipeline!.GetRenderState(global::Liberty.Graphics.RenderState.ZFunction, out zfunc);
        ClientDALib.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, out zwrite);
        if (depth_test)
        {
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        }
        else
        {
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        }
    }

    public void Destruct()
    {
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, zfunc);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, zwrite);
    }

    public void Dispose() => Destruct();

    public uint zfunc = 0;
    public uint zwrite = 0;
}

public static partial class Globals
{
    public static int Wireframe_DrawSolid(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in RGBA color, bool depth_test, float scale, bool ownTexture, int flags)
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

        flags |= (int)global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum;
        if (!children)
        {
            flags |= (int)global::Liberty.Rendering.Meshes.RenderFlags.DontRenderChildren;
        }
        return DrawScaled(camera, instance, scale, flags, material);
    }

    public static void Wireframe_Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in RGBA color, bool depth_test, float scale, int flags)
    {
        flags |= (int)(RF_WIREFRAME | global::Liberty.Rendering.Meshes.RenderFlags.DontCullFaces);
        if (!children)
        {
            flags |= (int)global::Liberty.Rendering.Meshes.RenderFlags.DontRenderChildren;
        }
        DrawAppearance(camera, instance, 1, flags, color, depth_test, scale);
    }

    public static void Wireframe_DrawHiddenLine(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, bool children, in RGBA color, float scale, int flags)
    {
        RGBA black = new RGBA(0, 0, 0, 0);
        Wireframe_DrawSolid(camera, instance, children, black, false, scale, false, flags);
        flags |= (int)(RF_WIREFRAME | global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum);
        if (!children)
        {
            flags |= (int)global::Liberty.Rendering.Meshes.RenderFlags.DontRenderChildren;
        }
        DrawAppearance(camera, instance, 1, flags, color, true, scale);
    }
}

internal static partial class Wireframe_cpp
{
    internal const uint RF_WIREFRAME = 0x8000;
    internal const uint RF_LOCAL_SCALE = 48;

    internal static bool GetAppearanceMaterial(int type, ref global::Liberty.Rendering.Materials.IMaterial? material)
    {
        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = ClientDALib.Appearance;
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

    internal static int DrawScaled(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, float scale, int flags, global::Liberty.Rendering.Materials.IMaterial? material)
    {
        if (scale != 1.0f)
        {
            Transform transform = Transform.Identity;
            transform.Orientation.Scale(scale);
            return (int)ClientDALib.Renderer!.RenderInstance(camera!, instance, 1.0f, (uint)flags | RF_LOCAL_SCALE, transform, material);
        }
        return (int)ClientDALib.Renderer!.RenderInstance(camera!, instance, 1.0f, (uint)flags, null, material);
    }

    internal static void DrawAppearance(global::Liberty.Engine.Cameras.IRenderCamera? camera, int instance, int type, int flags, in RGBA color, bool depth_test, float scale)
    {
        if (GetConfigOption(11) == 0 || instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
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
