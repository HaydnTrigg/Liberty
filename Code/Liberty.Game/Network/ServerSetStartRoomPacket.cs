namespace Liberty.Game.Network;

public class ServerSetStartRoomPacket : ValuePairPacket
{
    public ServerSetStartRoomPacket()
    {
        SetType(ServerPacketType.SetStartRoom);
    }
}
