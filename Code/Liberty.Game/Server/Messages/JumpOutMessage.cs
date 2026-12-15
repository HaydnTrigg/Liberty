namespace Liberty.Game.Server.Messages;

public sealed class JumpOutMessage : ControllerMessage
{
    public ObjectId Ship;
    public ObjectId Gate;
    public SystemId System;
}
