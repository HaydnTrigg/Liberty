namespace Liberty.Game.Network;

public class ServerScanNotifyPacket : ValuePairPacket
{
    public ServerScanNotifyPacket()
    {
        SetType(PacketType.ScanNotify);
    }
}
