namespace Liberty.Game.Content.Systems;

public class TradeLaneRingInfo
{
    public TradeLaneRingInfo()
    {
        RingId = ObjectId.None;
        PreviousRing = ObjectId.None;
        NextRing = ObjectId.None;
    }

    public ObjectId RingId;

    public Vector Position;

    public Transform Transform = Transform.Identity;

    public ObjectId PreviousRing;

    public ObjectId NextRing;
}
