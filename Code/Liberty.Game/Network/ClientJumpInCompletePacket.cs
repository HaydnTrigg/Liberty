namespace Liberty.Game.Network;

public class ClientJumpInCompletePacket : ValuePairPacket
{
    public ClientJumpInCompletePacket()
    {
        SetType(ClientPacketType.JumpInComplete);
    }
}
