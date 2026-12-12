namespace Liberty.Game.Network;

public class ClientHailPacket : ValueTripletPacket
{
    public ClientHailPacket()
    {
        SetType(ClientPacketType.Hail);
    }
}
