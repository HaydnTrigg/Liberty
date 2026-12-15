namespace Liberty.Client.Interface;

public class UITextEdit : RichTextEditWindow
{
    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        UIPage.TextParameters? textParameters = (UIPage.TextParameters?)setup;

        bool result = base.Setup(parent, null);
        ResetText("TextEdit");
        if (textParameters != null)
        {
            Width = textParameters.Width;
            Height = textParameters.Height;
            ResetText(textParameters.Text);
        }
        SetPassCancel(false);
        return result;
    }
}
