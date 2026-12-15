namespace Liberty.Game.Network;

public class ServerSystemSwitchOutPacket : ValuePairPacket
{
    public ServerSystemSwitchOutPacket()
    {
        SetType(PacketType.SystemSwitchOut);
    }
}
