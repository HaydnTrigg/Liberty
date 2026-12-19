using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Client.Test;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Client.Common;

public static class DisplayManager
{
    public static int ScreenWidth = 640;

    public static int ScreenHeight = 480;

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

                RenderHost.Pipeline.DestroyBuffers();
            }
        }

        s_shuttingDown = false;
    }

    public static void Activate(bool active)
    {
        s_windowActive = active;
        Mouse.SetWindowActive(active, ScreenWidth, ScreenHeight, s_windowFullscreen);
    }

    public static bool IsInScene() => IsDrawn() && IsDeviceReady && s_sceneBegun;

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
            Span<int> colorDepths = stackalloc int[] { 32, 24, 16 };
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
            bool geometry = RenderHost.Pipeline.Abilities.Geometry;
            width = geometry ? 1024u : 800u;
            height = geometry ? 768u : 600u;
            colorDepth = 32;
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
        if (!IsDrawn() || !FrameTiming.BeginRender())
        {
            return s_sceneBegun;
        }

        if (IsDeviceReady)
        {
            s_sceneBegun = RenderHost.Pipeline.BeginScene();
        }

        if (!s_sceneBegun)
        {
            Thread.Sleep(1000);
            if (CreateBuffers(ClientMain.MainWindow, ClientConfig.Current.Display, ClientConfig.Current.Display))
            {
                RenderHost.Pipeline.Clear(clearColor: true, clearDepth: true);
                if (RenderHost.Pipeline.Present())
                {
                    s_sceneBegun = RenderHost.Pipeline.BeginScene();
                }
            }
        }

        if (s_sceneBegun)
        {
            RenderHost.Pipeline.States.DitherEnable = ClientConfig.Current.Display.ColorBpp == 16 && s_dither;
            RenderHost.Pipeline.Stage(0).MipFilter = s_mipFilter;
        }

        return s_sceneBegun;
    }

    public static void EndScene()
    {
        RenderHost.Batcher.Flush(true);
        RenderHost.Pipeline.EndScene();

        OpenGl.Disable(GlCapability.Fog);
        OpenGl.DepthMask(true);
        OpenGl.Disable(GlCapability.Blend);
        OpenGl.Enable(GlCapability.DepthTest);
        OpenGl.DepthFunction(CompareFunction.LessEqual);
        OpenGl.Enable(GlCapability.CullFace);
    }

    public static void SwapBuffers()
    {
        OpenGl.FrameReset();
        long start = Stopwatch.GetTimestamp();
        IsDeviceReady = RenderHost.Pipeline.Present();
        TestDriver.SwapTimed(start);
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

    internal static TextureFilter s_mipFilter = TextureFilter.Point;

    public static bool IsDeviceReady { get; internal set; } = true;

    internal static bool s_windowActive = true;
    internal static bool s_windowFullscreen;
    internal static bool s_sceneBegun;
    internal static bool s_shuttingDown;
    internal static int s_screenShotCount;

    internal static bool IsDrawn() => s_windowActive || (!s_windowFullscreen && ClientConfig.Current.RunInactive);

    internal static void SetGamma()
    {
        if (RenderHost.Started)
        {
            RenderHost.Pipeline.SetGammaFunction(s_gamma, 0.0f, 1.0f, 0.0f);
        }
    }

    public class GammaCallback : PerformanceOptions.CallbackClass
    {
        public GammaCallback() : base("gamma_ramp") => NameTextId = NeuroNetPreferences.IdsOptionGamma;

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
        public DitherControlCallback() : base("DitherControl") => NameTextId = NeuroNetPreferences.IdsOptionDither;

        public override void Apply(float value) => s_dither = value >= 0.3;
    }

    public class MipFilterControlCallback : PerformanceOptions.CallbackClass
    {
        public MipFilterControlCallback() : base("MipFilterControlCallback")
        {
        }

        public override void Apply(float value) => s_mipFilter = TextureFilter.Point;
    }

    internal static void SetWindowMode(bool fullscreen, uint width, uint height)
    {
        DisplayManager.ScreenWidth = (int)width;
        DisplayManager.ScreenHeight = (int)height;
        s_windowFullscreen = fullscreen;
        Require(GameWindow.Main).SetMode(fullscreen, (int)width, (int)height, s_shuttingDown);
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
        IsDeviceReady = false;
        if (!mode.Fullscreen)
        {
            mode.ColorBpp = -1;

            Rect rect = new Rect
            {
                Right = User32.GetSystemMetrics(User32.MetricScreenWidth),
                Bottom = User32.GetSystemMetrics(User32.MetricScreenHeight),
            };
            if ((uint)rect.Right < mode.Width || (uint)rect.Bottom < mode.Height)
            {
                mode.Width = (uint)rect.Right;
                mode.Height = mode.Width * 3 / 4;
            }
        }

        mode.DepthBpp = -1;

        bool windowSet = false;
        if (mode.Fullscreen)
        {
            SetWindowMode(mode.Fullscreen, mode.Width, mode.Height);
            windowSet = true;
        }

        BuffersInfo requestedBuffers = new BuffersInfo
        {
            Width = mode.Width,
            Height = mode.Height,
            ColorDepth = mode.ColorBpp < 0 ? ColorDepth.Any : (ColorDepth)mode.ColorBpp,
            StencilBits = (uint)mode.StencilBpp,
            PresentationInterval = (uint)mode.PresentInterval,
            BufferCount = (uint)mode.BufferCount,
            Flip = mode.Flip,
            Fullscreen = mode.Fullscreen,
        };
        if (!RenderHost.Pipeline.CreateBuffers(window, in requestedBuffers, out BuffersInfo made))
        {
            Log.Warning($"DisplayManager: failed to create buffers ({mode.Width},{mode.Height}) {mode.ColorBpp},{mode.DepthBpp}");
            return false;
        }

        result.Width = made.Width;
        result.Height = made.Height;
        result.ColorBpp = (int)made.ColorDepth;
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
        IsDeviceReady = true;
        return true;
    }
}
