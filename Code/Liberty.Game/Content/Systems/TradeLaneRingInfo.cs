namespace Liberty.Game.Content.Systems;

public class TradeLaneRingInfo
{
    public TradeLaneRingInfo()
    {
        RingId = 0;
        PreviousRing = 0;
        NextRing = 0;
    }

    public uint RingId;

    public Vector Position;

    public Transform Transform = Transform.Identity;

    public uint PreviousRing;

    public uint NextRing;
}
