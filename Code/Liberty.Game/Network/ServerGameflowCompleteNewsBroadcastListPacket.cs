namespace Liberty.Game.Network;

public class ServerGameflowCompleteNewsBroadcastListPacket : ValuePacket
{
    public ServerGameflowCompleteNewsBroadcastListPacket()
    {
        SetType(ServerPacketType.GameflowCompleteNewsBroadcastList);
    }
}
