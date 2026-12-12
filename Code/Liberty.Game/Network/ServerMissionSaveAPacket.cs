namespace Liberty.Game.Network;

public class ServerMissionSaveAPacket : ValuePacket
{
    public ServerMissionSaveAPacket()
    {
        SetType(ServerPacketType.MissionSaveA);
    }
}
