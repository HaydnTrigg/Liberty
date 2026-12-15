namespace Liberty.Game.Network;

public class ServerLandPacket : ValueTripletPacket
{
    public ServerLandPacket()
    {
        SetType(PacketType.Land);
    }
}
