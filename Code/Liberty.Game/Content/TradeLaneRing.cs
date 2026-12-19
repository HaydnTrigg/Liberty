namespace Liberty.Game.Content;

public class TradeLaneRing
{
    public TradeLaneRing()
    {
    }

    public TradeLaneRing(ObjectId id, in Vector position, in Transform orientation)
    {
        Ring = id;
        Position = position;
        Transform = orientation;
    }

    public ObjectId Ring;
    public Vector Position;
    public Transform Transform = Transform.Identity;

    public TradeLaneRing Clone()
    {
        return new TradeLaneRing(Ring, Position, Transform);
    }

    public void CopyFrom(TradeLaneRing other)
    {
        Ring = other.Ring;
        Position = other.Position;
        Transform = other.Transform;
    }
}
