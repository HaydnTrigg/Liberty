namespace Liberty.Game.Network;

public class ClientSelectCharacterPacket : CharacterIdPacket
{
    public ClientSelectCharacterPacket()
    {
        SetType(PacketType.SelectCharacter);
    }
}
