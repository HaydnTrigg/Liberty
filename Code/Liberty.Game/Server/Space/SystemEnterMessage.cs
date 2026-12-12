namespace Liberty.Game.Server.Space;

public class SystemEnterMessage
{
    public SystemEnterMessage()
    {
        System = 0;
        FromSystem = 0;
        Client = 0;
        Gate = 0;
        Position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public uint System;
    public uint FromSystem;
    public uint Client;
    public uint Gate;
    public Vector Position;
}
