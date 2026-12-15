namespace Liberty.Game.Network;

public class ServerMissionSaveAPacket : ValuePacket
{
    public ServerMissionSaveAPacket()
    {
        SetType(PacketType.MissionSaveA);
    }
}
