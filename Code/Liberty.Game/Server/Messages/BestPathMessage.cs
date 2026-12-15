namespace Liberty.Game.Server.Messages;

public sealed class BestPathMessage : ControllerMessage
{
    public ClientId Client;
    public uint Id;
    public SystemId FromSystem;
    public Vector From;
    public Vector To;
    public SystemId ToSystem;
}
