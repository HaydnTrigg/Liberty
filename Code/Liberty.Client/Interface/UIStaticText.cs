namespace Liberty.Client.Interface;

public class UIStaticText : StaticText
{
    public float BoxWidth = 0.0f;

    public float BoxHeight = 0.0f;

    public override bool Setup(Window3D? parent, object? argument)
    {
        UIPage.TextParameters? textParameters = (UIPage.TextParameters?)argument;

        base.Setup(parent, argument);
        Active = false;
        SetText("StaticText");
        if (textParameters != null)
        {
            Width = BoxWidth = textParameters.Width;
            Height = BoxHeight = textParameters.Height;
            SetText(textParameters.Text);
            BackColor.SetRgba(0, 0, 0, 255);
        }
        return true;
    }

    public override void Place(in Transform transform)
    {
        base.Place(transform);

        Matrix3 orientation = transform.Orientation;
        Width = ProjectedWidth(orientation, BoxWidth, transform.Translation.Z);
        Height = ProjectedHeight(orientation, BoxHeight, transform.Translation.Z);
    }

    public override void Draw()
    {
        base.Draw();
    }

    internal static float ProjectedWidth(in Matrix3 orientation, float width, float depth)
    {
        return global::System.MathF.Abs((orientation * new Vector(width, 0.0f, depth)).X - (orientation * new Vector(0.0f, 0.0f, depth)).X);
    }

    internal static float ProjectedHeight(in Matrix3 orientation, float height, float depth)
    {
        return global::System.MathF.Abs((orientation * new Vector(0.0f, height, depth)).Y - (orientation * new Vector(0.0f, 0.0f, depth)).Y);
    }
}
