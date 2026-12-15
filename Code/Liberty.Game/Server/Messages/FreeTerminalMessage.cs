namespace Liberty.Game.Server.Messages;

public sealed class FreeTerminalMessage : ControllerMessage
{
    public ClientId Client;
    public ObjectId Object;
}
