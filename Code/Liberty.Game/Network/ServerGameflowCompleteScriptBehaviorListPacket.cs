namespace Liberty.Game.Network;

public class ServerGameflowCompleteScriptBehaviorListPacket : ValuePacket
{
    public ServerGameflowCompleteScriptBehaviorListPacket()
    {
        SetType(PacketType.GameflowCompleteScriptBehaviorList);
    }
}
