
using System.IO;
namespace Liberty.Client;
using static Liberty.Client.RenderMgr_cpp;

public partial class DisplayMode
{
    public void parse(CommandLine command_line)
    {
        for (uint i = 0; i < command_line.count; i++)
        {
            string word = command_line.words[i]!;
            if (!word.StartsWith('+') && !word.StartsWith('-'))
            {
                continue;
            }

            bool on = word[0] != '-';
            char option = word.Length > 1 ? char.ToUpperInvariant(word[1]) : '\0';
            word = word.Substring(global::System.Math.Min(2, word.Length));

            switch (option)
            {
                case 'F':
                    fullscreen = !on;
                    break;

                case 'W':
                    fullscreen = false;
                    break;

                case 'B':
                    flip = !on;
                    break;

                case 'M':
                    switch (LeadingNumber.Integer(word))
                    {
                        case 320:
                            width = 320;
                            height = 240;
                            break;

                        case 512:
                            width = 512;
                            height = 384;
                            break;

                        case 800:
                            width = 800;
                            height = 600;
                            break;

                        case 1024:
                            width = 1024;
                            height = 768;
                            break;

                        default:
                            width = 640;
                            height = 480;
                            break;
                    }
                    break;
            }
        }
    }
}

public static partial class Globals
{
    public static bool RenderMgr_Startup()
    {
        bool result = false;
        if (RenderHost.Started)
        {
            result = RenderHost.Pipeline.Startup(global::Liberty.Files.Profile.ProfileFile.Dacom?.Section("RenderPipeline")) >= global::Liberty.Graphics.GraphicsResult.Ok;
        }

        return result;
    }

    public static void RenderMgr_Shutdown(bool release)
    {
        if (!shuttingDown)
        {
            shuttingDown = true;
            nint hwnd = mainWindow;
            SetWindowMode(false, 10, 10);
            if (RenderHost.Started && release)
            {
                if (clientConfig.display.width > 0 && clientConfig.display.height > 0 && clientConfig.display.fullscreen)
                {
                    DisplayMode mode = clientConfig.display.Clone();
                    mode.fullscreen = false;
                    RenderMgr_SetDisplayMode(hwnd, mode);
                }

                RenderHost.Pipeline.CleanupVertexBuffers();
                RenderHost.Pipeline.DestroyBuffers();
            }
        }

        shuttingDown = false;
    }

    public static void RenderMgr_Activate(bool active)
    {
        if (windowFullscreen && !windowActive && active)
        {
            deviceReady = false;
        }

        windowActive = active;
        Mouse_SetWindowActive(active, screenWidth, screenHeight, windowFullscreen);
    }

    public static bool RenderMgr_IsInScene()
    {
        return IsDrawn() && deviceReady && sceneBegun;
    }

    public static void RenderMgr_SetDisplayMode(nint hwnd, DisplayMode requested)
    {
        DisplayMode mode = requested.Clone();
        bool result = CreateBuffers(hwnd, mode, clientConfig.display);
        if (result)
        {
            return;
        }

        if (!mode.fullscreen && clientConfig.display.width > 0 && clientConfig.display.height > 0)
        {
            global::System.Span<int> bpp = stackalloc int[] { 32, 24, 16 };
            for (int i = 0; i < 3; i++)
            {
                mode.color_bpp = bpp[i];
                mode.depth_bpp = -1;
                result = CreateBuffers(hwnd, mode, clientConfig.display);
                if (result)
                {
                    return;
                }
            }
        }

        if (clientConfig.display.width > 0 && clientConfig.display.height > 0)
        {
            CreateBuffers(hwnd, clientConfig.display, clientConfig.display);
        }

        SetWindowMode(false, 640, 480);
    }

    public static bool RenderMgr_Init(nint hwnd, DisplayMode requested, bool fullscreen)
    {
        DisplayMode mode = new();
        uint width, height;
        int bpp;
        if (requested.width > 0 && requested.height > 0)
        {
            mode.CopyFrom(requested);
            bpp = mode.color_bpp;
            height = mode.height;
            width = mode.width;
        }
        else
        {
            mode.fullscreen = fullscreen;
            uint version = 0;
            width = 800;
            height = 600;
            bpp = 16;
            RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.VertexShaderVersion, out version);
            version >>= 20;
            if (version >= 0x11)
            {
                uint geometry = 0;
                bpp = 32;
                RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGeometry, out geometry);
                if (geometry != 0)
                {
                    width = 1024;
                    height = 768;
                }
            }
        }

        (uint width, uint height, int bpp)[] modes = { (width, height, bpp), (800, 600, bpp), (800, 600, 16) };

        mode.depth_bpp = -1;
        bool result = false;
        foreach (var m in modes)
        {
            mode.width = m.width;
            mode.height = m.height;
            mode.color_bpp = m.bpp;
            result = CreateBuffers(hwnd, mode, clientConfig.display);
            if (result)
            {
                break;
            }
        }

        return result;
    }

    public static bool RenderMgr_BeginScene()
    {
        sceneBegun = false;
        if (!IsDrawn())
        {
            return sceneBegun;
        }

        if (deviceReady)
        {
            sceneBegun = RenderHost.Pipeline.BeginScene() >= global::Liberty.Graphics.GraphicsResult.Ok;
        }

        if (!sceneBegun)
        {
            global::System.Threading.Thread.Sleep(1000);
            if (CreateBuffers(mainWindow, clientConfig.display, clientConfig.display))
            {
                RenderHost.Pipeline.Clear(global::Liberty.Graphics.ClearFlags.Color | global::Liberty.Graphics.ClearFlags.Depth, null);
                if (RenderHost.Pipeline.Present() >= global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    sceneBegun = RenderHost.Pipeline.BeginScene() >= global::Liberty.Graphics.GraphicsResult.Ok;
                }
            }
        }

        if (sceneBegun)
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DitherEnable, clientConfig.display.color_bpp == 16 && dither ? 1u : 0u);
            RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MipFilter, (uint)mipFilter);
        }

        return sceneBegun;
    }

    public static void RenderMgr_EndScene()
    {
        RenderHost.Batcher.Flush(true);
        RenderHost.Pipeline.EndScene();

        glDisable(GL_FOG);
        glDepthMask(1);
        glDisable(GL_BLEND);
        glEnable(GL_DEPTH_TEST);
        glDepthFunc(global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        glEnable(GL_CULL_FACE);
    }

    public static void RenderMgr_SwapBuffers()
    {
        glFrameReset();
        deviceReady = RenderHost.Pipeline.Present() == global::Liberty.Graphics.GraphicsResult.Ok;
    }

    public static bool RenderMgr_IsDeviceReady()
    {
        return deviceReady;
    }

    public static void RenderMgr_ScreenShot()
    {
        string path = "";
        if (!GetScreenShotPath(ref path))
        {
            return;
        }

        string file;
        string name;
        do
        {
            name = $"screen{++screenShotCount}";
            file = Path.Join(path, name + ".BMP");
        }
        while (Path.Exists(file));

        if (RenderHost.Started)
        {
            RenderHost.Pipeline.CaptureNextFrame(file);
        }
    }
}

internal static partial class RenderMgr_cpp
{
    internal static float gamma = 1.3f;
    internal static bool dither = true;
    internal static int mipFilter = (int)global::Liberty.Graphics.D3D8Values.FilterPoint;
    internal static bool deviceReady = true;
    internal static bool windowActive = true;
    internal static bool windowFullscreen = false;
    internal static bool sceneBegun = false;
    internal static bool shuttingDown = false;
    internal static int screenShotCount = 0;

    internal static bool IsDrawn()
    {
        return windowActive || (!windowFullscreen && clientConfig.runInactive);
    }

    internal static void SetGamma()
    {
        if (RenderHost.Started)
        {
            RenderHost.Pipeline.SetGammaFunction(7u, gamma, 0.0f, 1.0f, 0.0f);
        }
    }

    public partial class GammaCallback : PerfOptions.CallbackClass
    {
        public GammaCallback() : base("gamma_ramp")
        {
            ids_name = 1332;
        }

        public override void apply(float v)
        {
            if (v >= 0.0f)
            {
                gamma = v + 1.0f;
                SetGamma();
            }
        }
    }

    public partial class DitherControlCallback : PerfOptions.CallbackClass
    {
        public DitherControlCallback() : base("DitherControl")
        {
            ids_name = 1663;
        }

        public override void apply(float v)
        {
            dither = v >= 0.3;
        }
    }

    public partial class MipFilterControlCallback : PerfOptions.CallbackClass
    {
        public MipFilterControlCallback() : base("MipFilterControlCallback")
        {
        }

        public override void apply(float v)
        {
            mipFilter = (int)global::Liberty.Graphics.D3D8Values.FilterPoint;
        }
    }

    internal static void SetWindowMode(bool fullscreen, uint width, uint height)
    {
        screenWidth = (int)width;
        screenHeight = (int)height;
        windowFullscreen = fullscreen;
        global::Liberty.Platform.GameWindow.Main!.SetMode(fullscreen, (int)width, (int)height, shuttingDown);
    }

    internal static bool CreateBuffers(nint hwnd, DisplayMode requested, DisplayMode result)
    {
        if (!RenderHost.Started)
        {
            return false;
        }

        if (requested.width == 0 || requested.height == 0)
        {
            return false;
        }

        DisplayMode mode = requested.Clone();
        deviceReady = false;
        if (!mode.fullscreen)
        {
            mode.color_bpp = -1;

            global::Liberty.Platform.Interop.Rect rect = new global::Liberty.Platform.Interop.Rect
            {
                Right = global::Liberty.Platform.Interop.User32.GetSystemMetrics(global::Liberty.Platform.Interop.User32.MetricScreenWidth),
                Bottom = global::Liberty.Platform.Interop.User32.GetSystemMetrics(global::Liberty.Platform.Interop.User32.MetricScreenHeight),
            };
            if ((uint)rect.Right < mode.width || (uint)rect.Bottom < mode.height)
            {
                mode.width = (uint)rect.Right;
                mode.height = mode.width * 3 / 4;
            }
        }

        mode.depth_bpp = -1;
        mode.adapter = -1;

        bool windowSet = false;
        if (mode.fullscreen)
        {
            SetWindowMode(mode.fullscreen, mode.width, mode.height);
            windowSet = true;
        }

        global::Liberty.Graphics.BuffersInfo requestedInfo = new global::Liberty.Graphics.BuffersInfo
        {
            Adapter = (uint)mode.adapter,
            Width = mode.width,
            Height = mode.height,
            Format = (uint)mode.color_bpp,
            DepthBits = (uint)mode.depth_bpp,
            StencilBits = (uint)mode.stencil_bpp,
            PresentationInterval = (uint)mode.present_interval,
            BufferCount = (uint)mode.buffer_count,
            Flip = mode.flip,
            Fullscreen = mode.fullscreen,
        };
        if (RenderHost.Pipeline.CreateBuffers(hwnd, in requestedInfo, out global::Liberty.Graphics.BuffersInfo made) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            GameLog.Warning($"Lancer/cmn/RenderMgr.cpp(214) : *** WARNING: RenderMgr - failed to create_buffers({mode.width},{mode.height}) {mode.color_bpp},{mode.depth_bpp}\n");
            return false;
        }

        result.adapter = (int)made.Adapter;
        result.width = made.Width;
        result.height = made.Height;
        result.color_bpp = (int)made.Format;
        result.depth_bpp = (int)made.DepthBits;
        result.stencil_bpp = (int)made.StencilBits;
        result.present_interval = (int)made.PresentationInterval;
        result.buffer_count = (int)made.BufferCount;
        result.flip = made.Flip;
        result.fullscreen = made.Fullscreen;

        SetGamma();

        if (!windowSet)
        {
            SetWindowMode(result.fullscreen, result.width, result.height);
        }

        glViewport(0, 0, screenWidth, screenHeight);
        InitializeRichText(screenHeight);
        ReinitializeRichTextFonts();
        glInit();
        Font_Reset();
        Win3D_Resize(screenWidth, screenHeight);
        if (currentEnvironment != null)
        {
            currentEnvironment.refresh_view((uint)screenWidth, (uint)screenHeight);
        }

        Mouse_SetWindowActive(windowActive, screenWidth, screenHeight, windowFullscreen);
        deviceReady = true;
        return true;
    }
}
