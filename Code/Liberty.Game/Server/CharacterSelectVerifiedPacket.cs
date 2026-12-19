namespace Liberty.Game.Server;

public class CharacterSelectVerifiedPacket() : Packet(PacketType.CharacterSelectVerified)
{
    public uint Vibe;
    public bool Accepted;

    protected override void Transfer()
    {
        Transfer(ref Vibe);
        Transfer(ref Accepted);
    }
}
