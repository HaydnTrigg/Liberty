namespace Liberty.Game.Network;

public class ServerLandPacket : ValueTripletPacket
{
    public ServerLandPacket()
    {
        SetType(ServerPacketType.Land);
    }
}
