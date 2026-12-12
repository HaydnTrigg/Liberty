using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public static class LoadingScreen
{
    public static void Start()
    {
        s_loadingScreen.Start = Timing.ReadTicks();
        s_showProgress = false;
        s_loadingScreen.Clear = false;
    }

    public static void Destroy()
    {
        s_loadingScreen.Image?.Delete();
        s_loadingScreen.Image = null;
        WindowManager.Destroy(s_loadingScreen._bar);
        s_loadingScreen.Destroyed = true;
    }

    public static void SetImage(string? file)
    {
        if (s_loadingScreen.Image != null)
        {
            s_loadingScreen.Image.Delete();
            s_loadingScreen.Image = null;
        }
        s_loadingScreen.Image = Intro.CreateImage();
        if (s_loadingScreen.Image != null)
        {
            s_loadingScreen.Image.Load(file);
        }
    }

    public static void ReleaseImage()
    {
        if (s_loadingScreen.Image != null)
        {
            s_loadingScreen.Image.Delete();
            s_loadingScreen.Image = null;
        }
    }

    public static void SetClear(bool clear)
    {
        s_loadingScreen.Clear = clear;
    }

    public static void Show()
    {
        s_loadingScreen.Show();
    }

    public static void CreateBar()
    {
        s_loadingScreen.CreateBar();
    }

    public static void Register()
    {
        LoadingProgress.Register(s_loadingScreen);
    }

    internal const uint IdsLoading = 124;

    internal const double BarDelay = 2.0;

    internal const float MinFrameTime = 0.05f;

    internal static bool s_showProgress = false;

    public class ProgressBar : WindowControl
    {
        public ProgressBar()
        {
            DeltaTime = 0.0f;
            Text = null;
            Model = null;
            s_showProgress = false;
            Active = false;
        }

        public override void Draw()
        {
        }

        public void Advance(float delta)
        {
            DeltaTime = delta < 0.0f ? 0.0f : delta < 1.0f ? delta : 1.0f;
        }

        public void DrawBar()
        {
            if (Model != null)
            {
                ModelLibraryRegister.Update(DeltaTime);
                Model.Draw();
            }
            if (Text != null)
            {
                Rgba color = InterfaceColors.LightBlue;
                Text.SetCustomColor(color, true);
                Text.Draw();
            }
        }

        public float DeltaTime;

        public TextControl? Text;

        public string Label = "";

        public StaticControl? Model;

        public override bool Setup(Window3D? parent, object? argument)
        {
            Text = CreateText("LoadingProgressText", "PageHeader", new Vector(-0.095f, 0.0192f, 0.0f), null, 0.2f, 0.04f,
                0, TextBox.AlignCenter, 0, true);
            Model = CreateStatic("LoadingProgressBar", "Interface\\Intro\\objects\\FRONT_loadingbar.cmp",
                new Vector(0.0f, 0.0f, -1.0f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, 0);
            SetOffset(new Vector(0.0f, 0.0f, -1.0f));
            string buffer = Label;
            ResourceStrings.Load(IdsLoading, ref buffer, 32);
            Label = buffer;
            if (Text != null)
            {
                Text.ReplaceText(Label);
            }
            return base.Setup(parent, argument);
        }

        public override void Update()
        {
            if (s_showProgress)
            {
                SetHidden(false);
                Active = true;
            }
            else
            {
                SetHidden(true);
                Active = false;
            }
            base.Update();
        }

        public override void UpdateDisabled()
        {
            if (s_showProgress)
            {
                SetHidden(false);
                Active = true;
            }
            base.UpdateDisabled();
        }
    }

    public class Screen : ILoadingScreen
    {
        public ImageBase? Image;

        internal ProgressBar? _bar;

        public long Start = 0;

        public long Last = 0;

        public bool Clear = true;

        public bool Destroyed = false;

        public void CreateBar()
        {
            if (_bar == null)
            {
                _bar = new ProgressBar();
                _bar.Setup(null, 0);
                _bar.Name = "LoadingProgressBar";
                _bar.Type = "LoadingProgressBar";
            }
        }

        public void Refresh()
        {
            if (!Destroyed)
            {
                long now = Timing.ReadTicks();
                if (!s_showProgress)
                {
                    if (Timing.Seconds(now - Start) > BarDelay)
                    {
                        Show();
                    }
                }
                else
                {
                    float delta = (float)Timing.Seconds(now - Last);
                    if (global::System.MathF.Abs(delta) > MinFrameTime)
                    {
                        Update(delta);
                    }
                }
            }
        }

        public void Show()
        {
            s_showProgress = true;
            Update(-1.0f);
        }

        public void Update(float delta)
        {
            if (Destroyed)
            {
                return;
            }

            Last = Timing.ReadTicks();
            bool ready = DisplayManager.IsInScene();
            if (ready)
            {
                ready = DisplayManager.BeginScene();
            }
            if (!ready)
            {
                return;
            }

            if (Image != null)
            {
                Image.Draw();
            }
            else if (Clear)
            {
                OpenGl.ClearColor(0.0f, 0.0f, 0.0f, 0.0f);
                OpenGl.Clear(global::Liberty.Graphics.ClearFlags.Color | global::Liberty.Graphics.ClearFlags.Depth);
            }

            if (_bar != null && s_showProgress)
            {
                WindowManager.BeginDraw();
                _bar.Advance(delta);
                _bar.DrawBar();
                WindowManager.EndDraw();
            }

            Font.Flush();
            DisplayManager.EndScene();
            DisplayManager.SwapBuffers();
        }
    }

    internal static Screen s_loadingScreen = new();
}
