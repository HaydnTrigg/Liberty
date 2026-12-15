namespace Liberty.Game.Server.Messages;

public sealed class PopUpDialogMessage : ControllerMessage
{
    public ClientId Client;
    public DialogButton Button;
}
