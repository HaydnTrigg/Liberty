namespace Liberty.Game.Network;

public class ServerGameflowCompleteMissionComputerListPacket : ValuePacket
{
    public ServerGameflowCompleteMissionComputerListPacket()
    {
        SetType(ServerPacketType.GameflowCompleteMissionComputerList);
    }
}
