namespace Liberty.Game.Network;

public class ServerGameflowDestroyNewsBroadcastPacket : ValuePairPacket
{
    public ServerGameflowDestroyNewsBroadcastPacket()
    {
        SetType(ServerPacketType.GameflowDestroyNewsBroadcast);
    }
}
