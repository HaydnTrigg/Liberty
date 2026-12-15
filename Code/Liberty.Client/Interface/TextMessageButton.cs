namespace Liberty.Client.Interface;

public class TextMessageButton : TextWindow
{
    public TextMessageButton()
    {
        Message = 0;
    }

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (mouseEvent.Type == WindowEventType.Pressed && mouseEvent.Key == -1 && Parent != null)
        {
            return Parent.HandleCommand(WindowCommand.TextMessageButtonClicked, null, Message);
        }
        return false;
    }

    public override void OnMouseEnter(in Vector mouse)
    {
        InterfaceSound.PlayRollover();
    }

    public int Message;

    public void Create(Window3D? parent, string? text, float width, float height, int message)
    {
        this.Message = message;
        Setup(parent, null);
        this.Width = width;
        this.Height = height;
        SetText(text);
        SetFont("ButtonText", 1.0f);
    }
}
