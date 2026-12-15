using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class ToolTip : TextWindow
{
    public ToolTip()
    {
        Initialize();
        Visible = false;
        Window = this;
    }

    public override bool HitTest(in Vector mouse)
    {
        return false;
    }

    public bool IsShownTip(ToolTipInfo tip)
    {
        if (ShownTip.Id != tip.Id || ShownTip.HasPosition != tip.HasPosition)
        {
            return false;
        }
        return !ShownTip.HasPosition || (ShownTip.Position.X == tip.Position.X && ShownTip.Position.Y == tip.Position.Y);
    }

    public new void HideTip()
    {
        Visible = false;
        Dismissed = false;
    }

    public ToolTipInfo ShownTip = new();

    public bool WasShown;

    public bool Dismissed;

    public float InstantShowTimeLeft;

    public float HoverTime;

    public bool Requested;

    public static ToolTip? Window;

    protected override void Destruct()
    {
        if (Window == this)
        {
            Window = null;
        }
        ShownTip.Delete();
        base.Destruct();
    }

    public new void Initialize()
    {
        ZOrder = 10;
        InstantShowTimeLeft = 0.0f;
        HoverTime = 0.0f;
        WasShown = false;
        Dismissed = false;
        Requested = false;
        Text.SetFont(Font.FindFont("ToolTip"));
        Text.SetWrap(true);
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        base.Setup(parent, setup);
        Visible = false;
        Layer = NeuroNet.TopLayer;
        return true;
    }

    public void SetTip(ToolTipInfo tip)
    {
        ShownTip.Id = tip.Id;
        ShownTip.TextId = tip.TextId;
        ShownTip.Position = tip.Position;
        ShownTip.Offset = tip.Offset;
        ShownTip.HasPosition = tip.HasPosition;

        BackColor = s_backColor;
        Color = s_textColor;
        Size = PopupTextSize;

        string tipText;
        if (tip.Text.Value == null)
        {
            string buffer = "";
            if (ResourceStrings.Load(ShownTip.TextId, ref buffer, 128) == 0)
            {
                buffer = "";
            }
            tipText = buffer;
        }
        else
        {
            tipText = tip.Text.Value;
        }

        if (tipText == " ")
        {
            HideTip();
            return;
        }

        KeyBinding binding = new();
        if (tip.Command != UserCommand.None && KeyMap.FindBinding(tip.Command, binding) && binding.Key != 0)
        {
            string name = "";
            KeyMap.GetKeyName(binding, ref name, 256);
            tipText += " (";
            tipText += name;
            tipText += ")";
        }

        SetText(tipText);
        Place(tip);
    }

    public void Place(ToolTipInfo tip)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = WindowManager.Camera.Pane;
        Vector topLeft = MouseRay.ScreenToWorld(WindowManager.Camera, (float)pane.Left, (float)pane.Top);
        Vector bottomRight = MouseRay.PixelToWorld(WindowManager.Camera, pane.Right, pane.Bottom);
        Vector position = WindowManager.GetMousePosition();

        position = position * (-1.0f / position.Z);
        topLeft = topLeft * (-1.0f / topLeft.Z);
        bottomRight = bottomRight * (-1.0f / bottomRight.Z);

        if (tip.HasPosition)
        {
            position = tip.Position;
            position.X -= tip.Offset.X;
            position.Y -= tip.Offset.Y;
            position = position * (-1.0f / position.Z);
            position.X += 0.004f;
            position.Y -= 0.03f;
        }

        Text.SetSize(TextWidth, Transform.Translation.Z);
        uint pixels = Text.GetSize().Width + 4;
        float tipWidth = pixels / (WindowManager.Camera.HorizontalProjectionConstant * WindowManager.Camera.ZNear);
        if (position.X + tipWidth > bottomRight.X)
        {
            position.X = bottomRight.X - tipWidth;
        }
        if (position.X < topLeft.X)
        {
            position.X = topLeft.X + 0.004f;
        }

        float textHeight = LineHeight * Size;
        if (position.Y + textHeight < bottomRight.Y)
        {
            position.Y -= textHeight * 1.5f;
        }

        MoveTo(position);
    }

    public void Tick(double deltaTime)
    {
        if (!Requested)
        {
            HideTip();
        }
        Requested = false;

        if (!Mouse.IsEnabled())
        {
            HideTip();
            return;
        }

        if (!Visible)
        {
            Active = false;
            if (InstantShowTimeLeft > 0.0f)
            {
                InstantShowTimeLeft -= (float)deltaTime;
                if (InstantShowTimeLeft < 0.0f)
                {
                    InstantShowTimeLeft = 0.0f;
                }
            }
        }
        else
        {
            InstantShowTimeLeft = ShowDelay;
        }

        WasShown = Visible;
        Visible = false;

        if (s_lastMousePosition.X == Mouse.Position.X && s_lastMousePosition.Y == Mouse.Position.Y)
        {
            HoverTime += (float)deltaTime;
        }
        else
        {
            s_lastMousePosition = Mouse.Position;
            HoverTime = 0.0f;
        }

        if (Mouse.LeftDown || Mouse.RightDown)
        {
            Dismissed = true;
        }
    }

    public void Request(ToolTipInfo tip)
    {
        Requested = true;
        if (!Mouse.IsEnabled())
        {
            HideTip();
            return;
        }

        Rollover.RequestTip(tip);
        if (PerformanceOptions.RequireCallback("enable_tooltips").Applied < 0.999)
        {
            return;
        }

        if (Dismissed && IsShownTip(tip))
        {
            Visible = false;
            return;
        }
        if (Dismissed)
        {
            Dismissed = false;
            InstantShowTimeLeft = 0.0f;
            HoverTime = 0.0f;
        }

        if (IsShownTip(tip) && WasShown)
        {
            Show();
            return;
        }
        if (InstantShowTimeLeft > 0.0f || HoverTime >= ShowDelay)
        {
            SetTip(tip);
            Show();
        }
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.DrawTextControls) ||
            !Visible || Letterbox.IsOn())
        {
            return;
        }

        NeuroNet.FlushControls();
        OpenGl.DepthMask(false);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.CullFace);

        Text.SetSize(TextWidth, Transform.Translation.Z);
        TextSize textSize = Text.GetSize();
        Width = (float)textSize.Width;
        Height = (float)textSize.Height;

        ScreenPoint screenPosition = Font.ToScreen(Transform.Translation);
        DrawBox(global::System.MathF.Floor(screenPosition.X), global::System.MathF.Floor(screenPosition.Y), Width + 3.0f, Height + 2.0f, BackColor);

        Font.SetColor(Color);
        TextBox box = new();
        box.X = screenPosition.X + 1.0f;
        box.Y = screenPosition.Y;
        box.Width = GetWidth();
        box.Height = GetHeight();
        box.HorizontalAlign = TextAlignment.Center;
        box.VerticalAlign = TextAlignment.Near;
        box.Draw(Text, 0.0f, 0.0f);

        OpenGl.Enable(GlCapability.DepthTest);
        OpenGl.DepthMask(true);
    }

    public static void DrawBox(float left, float top, float width, float height, in Rgba color)
    {
        OpenGl.PushProjection();
        OpenGl.OrthoScreen();

        OpenGl.Color4ubv(stackalloc byte[] { color.R, color.G, color.B, color.A });
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Begin(PrimitiveMode.Quads);
        OpenGl.Vertex3f(left, top, 0.0f);
        OpenGl.Vertex3f(left + width, top, 0.0f);
        OpenGl.Vertex3f(left + width, top + height, 0.0f);
        OpenGl.Vertex3f(left, top + height, 0.0f);
        OpenGl.End();

        OpenGl.Color4ubv(stackalloc byte[] { InterfaceColors.LightBlueAlpha.R, InterfaceColors.LightBlueAlpha.G, InterfaceColors.LightBlueAlpha.B, InterfaceColors.LightBlueAlpha.A });
        OpenGl.Begin(PrimitiveMode.LineLoop);
        OpenGl.Vertex3f(left, top, 0.0f);
        OpenGl.Vertex3f(left + width, top, 0.0f);
        OpenGl.Vertex3f(left + width, top + height, 0.0f);
        OpenGl.Vertex3f(left, top + height, 0.0f);
        OpenGl.End();

        OpenGl.PopProjection();
    }

    public static void Update(double deltaTime)
    {
        if (ToolTip.Window != null)
        {
            ToolTip.Window.Tick(deltaTime);
        }
    }

    public static bool IsRequested()
    {
        if (ToolTip.Window != null)
        {
            return ToolTip.Window.Requested;
        }
        return false;
    }

    public static bool GetShownTip(ToolTipInfo tip)
    {
        if (ToolTip.Window == null)
        {
            return false;
        }

        tip.Id = ToolTip.Window.ShownTip.Id;
        tip.TextId = ToolTip.Window.ShownTip.TextId;
        tip.Position = ToolTip.Window.ShownTip.Position;
        tip.Offset = ToolTip.Window.ShownTip.Offset;
        tip.HasPosition = ToolTip.Window.ShownTip.HasPosition;
        return true;
    }

    public static void RequestTip(ToolTipInfo tip)
    {
        if (ToolTip.Window != null)
        {
            ToolTip.Window.Request(tip);
        }
    }

    public static void HideWindow()
    {
        if (ToolTip.Window != null)
        {
            ToolTip.Window.HideTip();
        }
    }

    internal static readonly Rgba s_backColor = new(0x43, 0x61, 0x70, 0xFF);

    internal static readonly Rgba s_textColor = new(0xB9, 0xF7, 0xFF, 0xFF);

    internal const float TextWidth = 0.35f;

    internal const float ShowDelay = 0.25f;

    internal const float LineHeight = -42.0f;

    internal static global::Liberty.Platform.Interop.Point s_lastMousePosition = new global::Liberty.Platform.Interop.Point { X = 0, Y = 0 };
}
