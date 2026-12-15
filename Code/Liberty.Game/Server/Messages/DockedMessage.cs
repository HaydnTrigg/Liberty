namespace Liberty.Game.Server.Messages;

public sealed class DockedMessage : ControllerMessage
{
    public ObjectId Ship;
    public BaseId Target;
    public ObjectId Host;
    public bool Landed;
}
