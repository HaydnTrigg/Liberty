namespace Liberty.Game.Network;

public class ClientAbortMissionPacket : Packet
{
    public ClientAbortMissionPacket()
    {
        SetType(PacketType.AbortMission);
    }
}
