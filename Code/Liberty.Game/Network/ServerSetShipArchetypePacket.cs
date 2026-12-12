namespace Liberty.Game.Network;

public class ServerSetShipArchetypePacket : ValuePacket
{
    public ServerSetShipArchetypePacket()
    {
        SetType(ServerPacketType.SetShipArchetype);
    }
}
