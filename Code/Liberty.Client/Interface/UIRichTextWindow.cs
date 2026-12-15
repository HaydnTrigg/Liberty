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

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        UIPage.SizeParameters? sizeParameters = (UIPage.SizeParameters?)setup;

        bool result = base.Setup(parent, null);
        if (result && sizeParameters != null)
        {
            Width = sizeParameters.Width;
            Height = sizeParameters.Height;
        }
        return result;
    }
}
