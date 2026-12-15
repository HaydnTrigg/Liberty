namespace Liberty.Game.Network;

public class ClientRequestDifficultyScalePacket : FloatPacket
{
    public ClientRequestDifficultyScalePacket()
    {
        SetType(PacketType.RequestDifficultyScale);
        Value = 1.0f;
    }
}
