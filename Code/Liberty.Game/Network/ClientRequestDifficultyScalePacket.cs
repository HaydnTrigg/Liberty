namespace Liberty.Game.Network;

public class ClientRequestDifficultyScalePacket : FloatPacket
{
    public ClientRequestDifficultyScalePacket()
    {
        SetType(ClientPacketType.RequestDifficultyScale);
        Value = 1.0f;
    }
}
