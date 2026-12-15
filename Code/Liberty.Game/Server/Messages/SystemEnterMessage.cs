namespace Liberty.Game.Server.Messages;

public sealed class SystemEnterMessage : ControllerMessage
{
    public SystemEnterMessage()
    {
        System = SystemId.None;
        FromSystem = SystemId.None;
        Client = ClientId.None;
        Gate = ObjectId.None;
        Position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public SystemId System;
    public SystemId FromSystem;
    public ClientId Client;
    public ObjectId Gate;
    public Vector Position;
}
