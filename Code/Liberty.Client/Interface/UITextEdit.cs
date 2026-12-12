namespace Liberty.Client.Interface;

public class UITextEdit : RichTextEditWindow
{
    public override bool Setup(Window3D? parent, object? argument)
    {
        UIPage.TextParameters? textParameters = (UIPage.TextParameters?)argument;

        bool result = base.Setup(parent, 0);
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
