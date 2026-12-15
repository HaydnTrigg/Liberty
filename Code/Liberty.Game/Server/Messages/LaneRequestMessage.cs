namespace Liberty.Game.Server.Messages;

public sealed class LaneRequestMessage : ControllerMessage
{
    public ObjectId Ship;
    public ObjectId Target;
    public ObjectId NextRing;
    public SystemId System;
}
