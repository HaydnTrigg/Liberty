namespace Liberty.Game.Content.Messages;

public abstract class ShipObjectMessage : ControllerMessage
{
    public ObjectId Ship;
    public ObjectId Object;
    public SystemId System;
}
