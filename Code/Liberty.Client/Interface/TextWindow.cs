using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class TextWindow : Window3D
{
    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        WindowManager.SetParent(this, parent);
        WindowManager.Open(this);
        IsClosed = false;
        Active = true;
        Visible = true;
        Initialize();
        Width = 0.1f;
        Height = 0.1f;
        return true;
    }

    public override bool HitTest(in Vector mouse)
    {
        Vector hitPoint = mouse * (Transform.Translation.Z / mouse.Z);
        float deltaX = hitPoint.X - Transform.Translation.X;
        if (deltaX >= 0.0f && deltaX <= Width)
        {
            float deltaY = Transform.Translation.Y - hitPoint.Y;
            if (deltaY >= 0.0f && deltaY <= Height)
            {
                return true;
            }
        }
        return false;
    }

    public float GetWidth()
    {
        return Width;
    }

    public float GetHeight()
    {
        return Height;
    }

    internal const float PopupTextSize = 0.0011f;

    public TextBlock Text = new();

    public float Size;

    public float Width;

    public float Height;

    public Rgba Color = new();

    public Rgba BlinkColor = new();

    public Rgba BackColor = new();

    public TextAlignment HorizontalAlign;

    protected override void Destruct()
    {
        Text.Clear();
        base.OnClose();
        Text.Delete();
        base.Destruct();
    }

    public override void OnClose()
    {
        Text.Clear();
        base.OnClose();
    }

    public void Initialize()
    {
        HorizontalAlign = TextAlignment.Near;
        Size = DefaultTextSize;
        Color = InterfaceColors.LightBlue;
        BlinkColor = InterfaceColors.Yellow;
    }

    public virtual void SetText(string? text)
    {
        Text.SetText(text);
    }

    public void SetFont(string? nickname, float size)
    {
        Text.SetFont(Font.FindFont(nickname));
        this.Size = size;
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !Visible)
        {
            return;
        }

        bool mouseOver = WindowManager.GetMouseOver() == this;
        Rgba blink = InterfaceColors.Blink(BlinkColor);
        Font.SetColor(mouseOver ? blink : Color);

        Vector position = Transform.Translation;
        ScreenPoint extent = Font.SizeToScreen(Width, Height, position.Z);
        ScreenPoint screenPosition = Font.ToScreen(position);
        TextBox box = new();
        box.X = screenPosition.X;
        box.Y = screenPosition.Y;
        box.Width = extent.X;
        box.Height = extent.Y;
        box.HorizontalAlign = HorizontalAlign;
        box.VerticalAlign = TextAlignment.Near;
        box.Draw(Text, 0.0f, 0.0f);
    }

    internal const float DefaultTextSize = 0.002f;
}
