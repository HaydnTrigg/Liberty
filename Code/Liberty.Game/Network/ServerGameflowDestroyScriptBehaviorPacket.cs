namespace Liberty.Game.Network;

public class ServerGameflowDestroyScriptBehaviorPacket : ValuePairPacket
{
    public ServerGameflowDestroyScriptBehaviorPacket()
    {
        SetType(ServerPacketType.GameflowDestroyScriptBehavior);
    }
}
