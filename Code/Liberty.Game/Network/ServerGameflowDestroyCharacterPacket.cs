namespace Liberty.Game.Network;

public class ServerGameflowDestroyCharacterPacket : ValuePairPacket
{
    public ServerGameflowDestroyCharacterPacket()
    {
        SetType(ServerPacketType.GameflowDestroyCharacter);
    }
}
