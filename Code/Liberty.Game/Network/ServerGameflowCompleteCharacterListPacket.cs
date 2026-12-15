namespace Liberty.Game.Network;

public class ServerGameflowCompleteCharacterListPacket : ValuePacket
{
    public ServerGameflowCompleteCharacterListPacket()
    {
        SetType(PacketType.GameflowCompleteCharacterList);
    }
}
