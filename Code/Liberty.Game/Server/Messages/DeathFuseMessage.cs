namespace Liberty.Game.Server.Messages;

public sealed class DeathFuseMessage : ControllerMessage
{
    public SystemId System;
    public ObjectId Object;
    public float Time;
}
