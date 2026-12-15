namespace Liberty.Game.Server.Messages;

public abstract class TradelaneMessage : ControllerMessage
{
    public ObjectId Ship;
    public ObjectId FirstRing;
    public ObjectId SecondRing;
    public SystemId System;
}
