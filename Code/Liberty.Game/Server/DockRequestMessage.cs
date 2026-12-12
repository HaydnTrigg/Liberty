namespace Liberty.Game.Server;

public class DockRequestMessage
{
    public uint Ship;
    public uint Target;
    public uint System;
    public bool NoTimeout;
}
