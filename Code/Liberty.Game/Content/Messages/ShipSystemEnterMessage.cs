namespace Liberty.Game.Content.Messages;

public sealed class ShipSystemEnterMessage : ControllerMessage
{
    public ObjectId Ship;
    public SystemId System;
    public ObjectId Gate;
}
