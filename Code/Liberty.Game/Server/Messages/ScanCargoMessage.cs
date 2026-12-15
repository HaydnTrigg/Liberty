namespace Liberty.Game.Server.Messages;

public sealed class ScanCargoMessage : ControllerMessage
{
    public ObjectId Scanner;
    public ObjectId Target;
}
