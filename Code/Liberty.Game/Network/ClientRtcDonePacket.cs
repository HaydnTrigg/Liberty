namespace Liberty.Game.Network;

public class ClientRtcDonePacket : ValuePacket
{
    public ClientRtcDonePacket()
    {
        SetType(PacketType.RtcDone);
    }
}
