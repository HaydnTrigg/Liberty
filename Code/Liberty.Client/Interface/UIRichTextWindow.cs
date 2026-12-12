namespace Liberty.Client.Interface;

public class UIRichTextWindow : RichTextWindow
{
    public UIRichTextWindow()
    {
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        UIPage.SizeParameters? sizeParameters = (UIPage.SizeParameters?)argument;

        bool result = base.Setup(parent, 0);
        if (result && sizeParameters != null)
        {
            Width = sizeParameters.Width;
            Height = sizeParameters.Height;
        }
        return result;
    }
}
