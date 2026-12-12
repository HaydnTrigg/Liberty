namespace Liberty.Game.Network;

public class ClientMissionSaveBPacket : ValuePacket
{
    public ClientMissionSaveBPacket()
    {
        SetType(ClientPacketType.MissionSaveB);
    }
}
