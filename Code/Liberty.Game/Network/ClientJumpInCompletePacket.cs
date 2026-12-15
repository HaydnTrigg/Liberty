namespace Liberty.Game.Network;

public class ClientJumpInCompletePacket : ValuePairPacket
{
    public ClientJumpInCompletePacket()
    {
        SetType(PacketType.JumpInComplete);
    }
}
