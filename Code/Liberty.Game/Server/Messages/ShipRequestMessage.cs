namespace Liberty.Game.Server.Messages;

public abstract class ShipRequestMessage : ControllerMessage
{
    public ObjectId Ship;
    public ObjectId Target;
    public SystemId System;
}
