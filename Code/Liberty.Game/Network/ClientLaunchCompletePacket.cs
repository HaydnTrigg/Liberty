namespace Liberty.Game.Network;

public class ClientLaunchCompletePacket : ValuePairPacket
{
    public ClientLaunchCompletePacket()
    {
        SetType(ClientPacketType.LaunchComplete);
    }
}
