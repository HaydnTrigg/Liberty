namespace Liberty.Game.Server.Messages;

public sealed class HailMessage : ControllerMessage
{
    public ObjectId Ship;
    public ObjectId Target;
    public SystemId System;
}
