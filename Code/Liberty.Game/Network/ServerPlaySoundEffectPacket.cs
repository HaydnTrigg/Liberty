namespace Liberty.Game.Network;

public class ServerPlaySoundEffectPacket : ValuePacket
{
    public ServerPlaySoundEffectPacket()
    {
        SetType(ServerPacketType.PlaySoundEffect);
    }
}
