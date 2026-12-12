namespace Liberty.Game.Network;

public class ServerGameflowDestroyMissionComputerPacket : ValuePairPacket
{
    public ServerGameflowDestroyMissionComputerPacket()
    {
        SetType(ServerPacketType.GameflowDestroyMissionComputer);
    }
}
