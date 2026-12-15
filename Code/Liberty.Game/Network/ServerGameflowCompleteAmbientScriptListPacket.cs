namespace Liberty.Game.Network;

public class ServerGameflowCompleteAmbientScriptListPacket : ValuePacket
{
    public ServerGameflowCompleteAmbientScriptListPacket()
    {
        SetType(PacketType.GameflowCompleteAmbientScriptList);
    }
}
