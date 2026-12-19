namespace Liberty.Game.Server.Messages;

public sealed class SystemEnterMessage : ControllerMessage
{
    public SystemId System;
    public SystemId FromSystem;
    public ClientId Client;
    public ObjectId Gate;
    public Vector Position;
}
