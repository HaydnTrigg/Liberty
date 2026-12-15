namespace Liberty.Game.Server;

public class ActivateObjectPacket
{
    public ObjectId Id;
    public bool Active;
    public uint DockPointOrShip;
}
