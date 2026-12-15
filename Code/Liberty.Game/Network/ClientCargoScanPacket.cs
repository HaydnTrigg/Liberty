namespace Liberty.Game.Network;

public class ClientCargoScanPacket : ValuePairPacket
{
    public ClientCargoScanPacket()
    {
        SetType(PacketType.CargoScan);
    }
}
