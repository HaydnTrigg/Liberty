namespace Liberty.Game.Network;

public class ClientRequestShipArchetypePacket : ValuePacket
{
    public ClientRequestShipArchetypePacket()
    {
        SetType(PacketType.RequestShipArchetype);
    }
}
