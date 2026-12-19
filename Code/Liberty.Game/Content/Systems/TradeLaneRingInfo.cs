namespace Liberty.Game.Content.Systems;

public class TradeLaneRingInfo
{
    public ObjectId RingId;

    public Vector Position;

    public Transform Transform = Transform.Identity;

    public ObjectId PreviousRing;

    public ObjectId NextRing;
}
