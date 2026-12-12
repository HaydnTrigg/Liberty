namespace Liberty.Game.Network;

public class ClientSystemSwitchOutCompletePacket : ValuePacket
{
    public ClientSystemSwitchOutCompletePacket()
    {
        SetType(ClientPacketType.SystemSwitchOutComplete);
    }
}
