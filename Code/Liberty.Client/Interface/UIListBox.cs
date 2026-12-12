namespace Liberty.Client.Interface;

public class UIListBox : ListBox
{
    public float BoxWidth = 0.0f;

    public float BoxHeight = 0.0f;

    public override bool Setup(Window3D? parent, object? argument)
    {
        UIPage.SizeParameters? sizeParameters = (UIPage.SizeParameters?)argument;

        Reset();
        SetupOwn(parent);
        if (sizeParameters != null)
        {
            Width = BoxWidth = sizeParameters.Width;
            Height = BoxHeight = sizeParameters.Height;
        }
        return true;
    }

    public override void Place(in Transform transform)
    {
        base.Place(transform);

        Matrix3 orientation = Transform.Orientation;
        Width = UIStaticText.ProjectedWidth(orientation, BoxWidth, transform.Translation.Z);
        Height = UIStaticText.ProjectedHeight(orientation, BoxHeight, transform.Translation.Z);
    }

    public override void Draw()
    {
        base.Draw();
    }
}
