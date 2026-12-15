namespace Liberty.Game.Network;

public class ClientDestroyCharacterPacket : CharacterIdPacket
{
    public ClientDestroyCharacterPacket()
    {
        SetType(PacketType.DestroyCharacter);
    }
}
