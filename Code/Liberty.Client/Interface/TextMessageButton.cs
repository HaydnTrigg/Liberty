namespace Liberty.Client.Interface;

public class TextMessageButton : TextWindow
{
    public TextMessageButton()
    {
        Message = 0;
    }

    public override bool OnMouseButton(WindowEvent? mouseEvent)
    {
        if (mouseEvent!.Type == WindowEvent.Pressed && mouseEvent.Key == -1 && Parent != null)
        {
            return Parent.HandleCommand(ControlNotification.TextMessageButtonClicked, null, Message);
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
        Setup(parent, 0);
        this.Width = width;
        this.Height = height;
        SetText(text);
        SetFont("ButtonText", 1.0f);
    }
}
