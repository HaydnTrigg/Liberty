
namespace Liberty.Client;
using static Liberty.Client.LoadingScreen_cpp;

public static partial class Globals
{
    public static void LoadingScreen_CreateBar()
    {
        loadingScreen.create_bar();
    }

    public static void LoadingScreen_Register()
    {
        RegisterLoadingScreen(loadingScreen);
    }

    public static void LoadingScreen_Start()
    {
        loadingScreen.start = Timing.read_ticks();
        showProgress = false;
        loadingScreen.clear = false;
    }

    public static void LoadingScreen_Destroy()
    {
        loadingScreen.image?.Delete();
        loadingScreen.image = null;
        Win3D_Destroy(loadingScreen.bar);
        loadingScreen.destroyed = true;
    }

    public static void LoadingScreen_SetImage(string? file)
    {
        if (loadingScreen.image != null)
        {
            loadingScreen.image.Delete();
            loadingScreen.image = null;
        }
        loadingScreen.image = Intro_CreateImage();
        if (loadingScreen.image != null)
        {
            loadingScreen.image.load(file);
        }
    }

    public static void LoadingScreen_ReleaseImage()
    {
        if (loadingScreen.image != null)
        {
            loadingScreen.image.Delete();
            loadingScreen.image = null;
        }
    }

    public static void LoadingScreen_SetClear(bool clear)
    {
        loadingScreen.clear = clear;
    }

    public static void LoadingScreen_Show()
    {
        loadingScreen.show();
    }

    public static int GetConfigOption(ConfigOption option)
    {
        if (option < CONFIG_OPTION_COUNT)
        {
            return clientConfig.options[(int)option];
        }
        return 0;
    }

    public static bool ConfigOptionOn(ConfigOption option)
    {
        return GetConfigOption(option) != 0;
    }
}

internal static partial class LoadingScreen_cpp
{
    internal const uint IDS_LOADING = 124;
    internal const double BAR_DELAY = 2.0;
    internal const float MIN_FRAME_TIME = 0.05f;
    internal static bool showProgress = false;

    public partial class LoadingProgressBar : WinControl
    {
        public LoadingProgressBar()
        {
            dt = 0.0f;
            text = null;
            model = null;
            showProgress = false;
            active = false;
        }

        public override void draw()
        {
        }

        public void advance(float delta)
        {
            dt = delta < 0.0f ? 0.0f : delta < 1.0f ? delta : 1.0f;
        }

        public void draw_bar()
        {
            if (model != null)
            {
                MaterialLib_Update(dt);
                model.draw();
            }
            if (text != null)
            {
                RGBA color = colorLightBlue;
                text.set_custom_color(color, true);
                text.draw();
            }
        }

        public float dt;
        public TextControl? text;
        public string label = "";
        public StaticControl? model;
    }

    public partial class LoadingScreen : ILoadingScreen
    {
        public IImage? image;
        internal LoadingProgressBar? bar;
        public long start = 0;
        public long last = 0;
        public bool clear = true;
        public bool destroyed = false;
    }

    internal static LoadingScreen loadingScreen = new();

    public partial class LoadingProgressBar
    {
        public override bool setup(Win3D? parent, object? param)
        {
            text = create_text("LoadingProgressText", "PageHeader", new Vector(-0.095f, 0.0192f, 0.0f), null, 0.2f, 0.04f,
                0, TextBox.ALIGN_CENTER, 0, true);
            model = create_static("LoadingProgressBar", "Interface\\Intro\\objects\\FRONT_loadingbar.cmp",
                new Vector(0.0f, 0.0f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            set_offset(new Vector(0.0f, 0.0f, -1.0f));
            string buffer = label;
            LoadResourceString(IDS_LOADING, ref buffer, 32);
            label = buffer;
            if (text != null)
            {
                text.replace_text(label);
            }
            return base.setup(parent, param);
        }

        public override void update()
        {
            if (showProgress)
            {
                set_hidden(false);
                active = true;
            }
            else
            {
                set_hidden(true);
                active = false;
            }
            base.update();
        }

        public override void update_disabled()
        {
            if (showProgress)
            {
                set_hidden(false);
                active = true;
            }
            base.update_disabled();
        }
    }

    public partial class LoadingScreen
    {
        public void create_bar()
        {
            if (bar == null)
            {
                bar = new LoadingProgressBar();
                bar.setup(null, 0);
                bar.name = "LoadingProgressBar";
                bar.type = "LoadingProgressBar";
            }
        }

        public override void refresh()
        {
            if (!destroyed)
            {
                long now = Timing.read_ticks();
                if (!showProgress)
                {
                    if (Timing.seconds(now - start) > BAR_DELAY)
                    {
                        show();
                    }
                }
                else
                {
                    float delta = (float)Timing.seconds(now - last);
                    if (global::System.MathF.Abs(delta) > MIN_FRAME_TIME)
                    {
                        update(delta);
                    }
                }
            }
        }

        public void show()
        {
            showProgress = true;
            update(-1.0f);
        }

        public void update(float delta)
        {
            if (destroyed)
            {
                return;
            }

            last = Timing.read_ticks();
            bool ready = RenderMgr_IsInScene();
            if (ready)
            {
                ready = RenderMgr_BeginScene();
            }
            if (!ready)
            {
                return;
            }

            if (image != null)
            {
                image.draw();
            }
            else if (clear)
            {
                glClearColor(0.0f, 0.0f, 0.0f, 0.0f);
                glClear(global::Liberty.Graphics.ClearFlags.Color | global::Liberty.Graphics.ClearFlags.Depth);
            }

            if (bar != null && showProgress)
            {
                Win3D_BeginDraw();
                bar.advance(delta);
                bar.draw_bar();
                Win3D_EndDraw();
            }

            Font_Flush();
            RenderMgr_EndScene();
            RenderMgr_SwapBuffers();
        }
    }
}
