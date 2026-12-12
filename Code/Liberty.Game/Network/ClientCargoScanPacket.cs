namespace Liberty.Game.Network;

public class ClientCargoScanPacket : ValuePairPacket
{
    public ClientCargoScanPacket()
    {
        SetType(ClientPacketType.CargoScan);
    }
}
