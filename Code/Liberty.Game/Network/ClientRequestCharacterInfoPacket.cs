namespace Liberty.Game.Network;

public class ClientRequestCharacterInfoPacket : Packet
{
    public ClientRequestCharacterInfoPacket()
    {
        SetType(PacketType.RequestCharacterInfo);
    }
}
