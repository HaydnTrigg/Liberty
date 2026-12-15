namespace Liberty.Game.Content.Messages;

public abstract class ShipSystemMessage : ControllerMessage
{
    public ObjectId Ship;
    public SystemId System;
}
