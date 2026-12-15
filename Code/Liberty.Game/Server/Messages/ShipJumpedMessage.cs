namespace Liberty.Game.Server.Messages;

public sealed class ShipJumpedMessage : ControllerMessage
{
    public ObjectId Ship;
    public ObjectId Gate;
    public SystemId System;
}
