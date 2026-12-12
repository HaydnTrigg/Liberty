namespace Liberty.Game.Network;

public class ServerGameflowCompleteScriptBehaviorListPacket : ValuePacket
{
    public ServerGameflowCompleteScriptBehaviorListPacket()
    {
        SetType(ServerPacketType.GameflowCompleteScriptBehaviorList);
    }
}
