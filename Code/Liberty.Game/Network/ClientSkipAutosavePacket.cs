namespace Liberty.Game.Network;

public class ClientSkipAutosavePacket : Packet
{
    public ClientSkipAutosavePacket()
    {
        SetType(ClientPacketType.SkipAutosave);
    }
}
