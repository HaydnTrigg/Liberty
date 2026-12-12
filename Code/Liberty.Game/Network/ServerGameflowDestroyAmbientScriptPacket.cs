namespace Liberty.Game.Network;

public class ServerGameflowDestroyAmbientScriptPacket : ValuePairPacket
{
    public ServerGameflowDestroyAmbientScriptPacket()
    {
        SetType(ServerPacketType.GameflowDestroyAmbientScript);
    }
}
