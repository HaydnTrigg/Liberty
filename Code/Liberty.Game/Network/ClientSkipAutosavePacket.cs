namespace Liberty.Game.Network;

public class ClientSkipAutosavePacket : Packet
{
    public ClientSkipAutosavePacket()
    {
        SetType(PacketType.SkipAutosave);
    }
}
