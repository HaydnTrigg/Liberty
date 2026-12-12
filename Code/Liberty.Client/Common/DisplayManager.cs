using System.IO;
using Liberty.Client.Interface;

namespace Liberty.Client.Common;

public static class DisplayManager
{
    public static int ScreenWidth = 640;

    public static int ScreenHeight = 480;

    public static bool Startup()
    {
        bool result = false;
        if (RenderHost.Started)
        {
            result = RenderHost.Pipeline.Startup(global::Liberty.Files.Profile.ProfileFile.Dacom?.Section("RenderPipeline")) >= global::Liberty.Graphics.GraphicsResult.Ok;
        }

        return result;
    }

    public static void Shutdown(bool release)
    {
        if (!s_shuttingDown)
        {
            s_shuttingDown = true;
            nint window = ClientMain.MainWindow;
            SetWindowMode(false, 10, 10);
            if (RenderHost.Started && release)
            {
                if (ClientConfig.Current.Display.Width > 0 && ClientConfig.Current.Display.Height > 0 && ClientConfig.Current.Display.Fullscreen)
                {
                    DisplayMode mode = ClientConfig.Current.Display.Clone();
                    mode.Fullscreen = false;
                    SetDisplayMode(window, mode);
                }

                RenderHost.Pipeline.CleanupVertexBuffers();
                RenderHost.Pipeline.DestroyBuffers();
            }
        }

        s_shuttingDown = false;
    }

    public static void Activate(bool active)
    {
        if (s_windowFullscreen && !s_windowActive && active)
        {
            s_deviceReady = false;
        }

        s_windowActive = active;
        Mouse.SetWindowActive(active, ScreenWidth, ScreenHeight, s_windowFullscreen);
    }

    public static bool IsInScene()
    {
        return IsDrawn() && s_deviceReady && s_sceneBegun;
    }

    public static void SetDisplayMode(nint window, DisplayMode requested)
    {
        DisplayMode mode = requested.Clone();
        bool result = CreateBuffers(window, mode, ClientConfig.Current.Display);
        if (result)
        {
            return;
        }

        if (!mode.Fullscreen && ClientConfig.Current.Display.Width > 0 && ClientConfig.Current.Display.Height > 0)
        {
            global::System.Span<int> colorDepths = stackalloc int[] { 32, 24, 16 };
            for (int depthIndex = 0; depthIndex < 3; depthIndex++)
            {
                mode.ColorBpp = colorDepths[depthIndex];
                mode.DepthBpp = -1;
                result = CreateBuffers(window, mode, ClientConfig.Current.Display);
                if (result)
                {
                    return;
                }
            }
        }

        if (ClientConfig.Current.Display.Width > 0 && ClientConfig.Current.Display.Height > 0)
        {
            CreateBuffers(window, ClientConfig.Current.Display, ClientConfig.Current.Display);
        }

        SetWindowMode(false, 640, 480);
    }

    public static bool Initialize(nint window, DisplayMode requested, bool fullscreen)
    {
        DisplayMode mode = new();
        uint width, height;
        int colorDepth;
        if (requested.Width > 0 && requested.Height > 0)
        {
            mode.CopyFrom(requested);
            colorDepth = mode.ColorBpp;
            height = mode.Height;
            width = mode.Width;
        }
        else
        {
            mode.Fullscreen = fullscreen;
            uint version = 0;
            width = 800;
            height = 600;
            colorDepth = 16;
            RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.VertexShaderVersion, out version);
            version >>= 20;
            if (version >= 0x11)
            {
                uint geometry = 0;
                colorDepth = 32;
                RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGeometry, out geometry);
                if (geometry != 0)
                {
                    width = 1024;
                    height = 768;
                }
            }
        }

        (uint width, uint height, int colorDepth)[] modes = { (width, height, colorDepth), (800, 600, colorDepth), (800, 600, 16) };

        mode.DepthBpp = -1;
        bool result = false;
        foreach (var candidate in modes)
        {
            mode.Width = candidate.width;
            mode.Height = candidate.height;
            mode.ColorBpp = candidate.colorDepth;
            result = CreateBuffers(window, mode, ClientConfig.Current.Display);
            if (result)
            {
                break;
            }
        }

        return result;
    }

    public static bool BeginScene()
    {
        s_sceneBegun = false;
        if (!IsDrawn())
        {
            return s_sceneBegun;
        }

        if (s_deviceReady)
        {
            s_sceneBegun = RenderHost.Pipeline.BeginScene() >= global::Liberty.Graphics.GraphicsResult.Ok;
        }

        if (!s_sceneBegun)
        {
            global::System.Threading.Thread.Sleep(1000);
            if (CreateBuffers(ClientMain.MainWindow, ClientConfig.Current.Display, ClientConfig.Current.Display))
            {
                RenderHost.Pipeline.Clear(global::Liberty.Graphics.ClearFlags.Color | global::Liberty.Graphics.ClearFlags.Depth, null);
                if (RenderHost.Pipeline.Present() >= global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    s_sceneBegun = RenderHost.Pipeline.BeginScene() >= global::Liberty.Graphics.GraphicsResult.Ok;
                }
            }
        }

        if (s_sceneBegun)
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DitherEnable, ClientConfig.Current.Display.ColorBpp == 16 && s_dither ? 1u : 0u);
            RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MipFilter, (uint)s_mipFilter);
        }

        return s_sceneBegun;
    }

    public static void EndScene()
    {
        RenderHost.Batcher.Flush(true);
        RenderHost.Pipeline.EndScene();

        OpenGl.Disable(OpenGl.Fog);
        OpenGl.DepthMask(1);
        OpenGl.Disable(OpenGl.Blend);
        OpenGl.Enable(OpenGl.DepthTest);
        OpenGl.DepthFunction(global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        OpenGl.Enable(OpenGl.CullFace);
    }

    public static void SwapBuffers()
    {
        OpenGl.FrameReset();
        s_deviceReady = RenderHost.Pipeline.Present() == global::Liberty.Graphics.GraphicsResult.Ok;
    }

    public static bool IsDeviceReady()
    {
        return s_deviceReady;
    }

    public static void SaveScreenShot()
    {
        string path = "";
        if (!GamePaths.GetScreenShotPath(ref path))
        {
            return;
        }

        string file;
        string name;
        do
        {
            name = $"screen{++s_screenShotCount}";
            file = Path.Join(path, name + ".BMP");
        }
        while (Path.Exists(file));

        if (RenderHost.Started)
        {
            RenderHost.Pipeline.CaptureNextFrame(file);
        }
    }

    internal static float s_gamma = 1.3f;

    internal static bool s_dither = true;

    internal static int s_mipFilter = (int)global::Liberty.Graphics.D3D8Values.FilterPoint;

    internal static bool s_deviceReady = true;

    internal static bool s_windowActive = true;
    internal static bool s_windowFullscreen = false;
    internal static bool s_sceneBegun = false;
    internal static bool s_shuttingDown = false;
    internal static int s_screenShotCount = 0;

    internal static bool IsDrawn()
    {
        return s_windowActive || (!s_windowFullscreen && ClientConfig.Current.RunInactive);
    }

    internal static void SetGamma()
    {
        if (RenderHost.Started)
        {
            RenderHost.Pipeline.SetGammaFunction(7u, s_gamma, 0.0f, 1.0f, 0.0f);
        }
    }

    public class GammaCallback : PerformanceOptions.CallbackClass
    {
        public GammaCallback() : base("gamma_ramp")
        {
            NameTextId = 1332;
        }

        public override void Apply(float value)
        {
            if (value >= 0.0f)
            {
                s_gamma = value + 1.0f;
                SetGamma();
            }
        }
    }

    public class DitherControlCallback : PerformanceOptions.CallbackClass
    {
        public DitherControlCallback() : base("DitherControl")
        {
            NameTextId = 1663;
        }

        public override void Apply(float value)
        {
            s_dither = value >= 0.3;
        }
    }

    public class MipFilterControlCallback : PerformanceOptions.CallbackClass
    {
        public MipFilterControlCallback() : base("MipFilterControlCallback")
        {
        }

        public override void Apply(float value)
        {
            s_mipFilter = (int)global::Liberty.Graphics.D3D8Values.FilterPoint;
        }
    }

    internal static void SetWindowMode(bool fullscreen, uint width, uint height)
    {
        DisplayManager.ScreenWidth = (int)width;
        DisplayManager.ScreenHeight = (int)height;
        s_windowFullscreen = fullscreen;
        global::Liberty.Platform.GameWindow.Main!.SetMode(fullscreen, (int)width, (int)height, s_shuttingDown);
    }

    internal static bool CreateBuffers(nint window, DisplayMode requested, DisplayMode result)
    {
        if (!RenderHost.Started)
        {
            return false;
        }

        if (requested.Width == 0 || requested.Height == 0)
        {
            return false;
        }

        DisplayMode mode = requested.Clone();
        s_deviceReady = false;
        if (!mode.Fullscreen)
        {
            mode.ColorBpp = -1;

            global::Liberty.Platform.Interop.Rect rect = new global::Liberty.Platform.Interop.Rect
            {
                Right = global::Liberty.Platform.Interop.User32.GetSystemMetrics(global::Liberty.Platform.Interop.User32.MetricScreenWidth),
                Bottom = global::Liberty.Platform.Interop.User32.GetSystemMetrics(global::Liberty.Platform.Interop.User32.MetricScreenHeight),
            };
            if ((uint)rect.Right < mode.Width || (uint)rect.Bottom < mode.Height)
            {
                mode.Width = (uint)rect.Right;
                mode.Height = mode.Width * 3 / 4;
            }
        }

        mode.DepthBpp = -1;
        mode.Adapter = -1;

        bool windowSet = false;
        if (mode.Fullscreen)
        {
            SetWindowMode(mode.Fullscreen, mode.Width, mode.Height);
            windowSet = true;
        }

        global::Liberty.Graphics.BuffersInfo requestedBuffers = new global::Liberty.Graphics.BuffersInfo
        {
            Adapter = (uint)mode.Adapter,
            Width = mode.Width,
            Height = mode.Height,
            Format = (uint)mode.ColorBpp,
            DepthBits = (uint)mode.DepthBpp,
            StencilBits = (uint)mode.StencilBpp,
            PresentationInterval = (uint)mode.PresentInterval,
            BufferCount = (uint)mode.BufferCount,
            Flip = mode.Flip,
            Fullscreen = mode.Fullscreen,
        };
        if (RenderHost.Pipeline.CreateBuffers(window, in requestedBuffers, out global::Liberty.Graphics.BuffersInfo made) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            GameLog.Warning($"DisplayManager: failed to create buffers ({mode.Width},{mode.Height}) {mode.ColorBpp},{mode.DepthBpp}");
            return false;
        }

        result.Adapter = (int)made.Adapter;
        result.Width = made.Width;
        result.Height = made.Height;
        result.ColorBpp = (int)made.Format;
        result.DepthBpp = (int)made.DepthBits;
        result.StencilBpp = (int)made.StencilBits;
        result.PresentInterval = (int)made.PresentationInterval;
        result.BufferCount = (int)made.BufferCount;
        result.Flip = made.Flip;
        result.Fullscreen = made.Fullscreen;

        SetGamma();

        if (!windowSet)
        {
            SetWindowMode(result.Fullscreen, result.Width, result.Height);
        }

        OpenGl.SetViewport(0, 0, DisplayManager.ScreenWidth, DisplayManager.ScreenHeight);
        Game.Common.RichTextLayout.Initialize(DisplayManager.ScreenHeight);
        Game.Common.RichTextLayout.ReinitializeFonts();
        OpenGl.Init();
        Font.Reset();
        WindowManager.Resize(DisplayManager.ScreenWidth, DisplayManager.ScreenHeight);
        if (ClientMain.CurrentEnvironment != null)
        {
            ClientMain.CurrentEnvironment.RefreshView((uint)DisplayManager.ScreenWidth, (uint)DisplayManager.ScreenHeight);
        }

        Mouse.SetWindowActive(s_windowActive, DisplayManager.ScreenWidth, DisplayManager.ScreenHeight, s_windowFullscreen);
        s_deviceReady = true;
        return true;
    }
}
