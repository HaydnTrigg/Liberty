namespace Liberty.Game.Content;

public class GuideWaypoint
{
    public GuideWaypoint()
    {
        Kind = GuideWaypointKind.StraightFlight;
    }

    public GuideWaypoint(in Vector start, in Vector end)
    {
        Kind = GuideWaypointKind.StraightFlight;
        Start = start;
        End = end;
    }

    public GuideWaypointKind Kind;

    public Vector Start;

    public Vector End;

    public ObjectId StartRing;

    public ObjectId EndRing;

    public GuideWaypoint Clone()
    {
        GuideWaypoint copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(GuideWaypoint other)
    {
        Kind = other.Kind;
        Start = other.Start;
        End = other.End;
        StartRing = other.StartRing;
        EndRing = other.EndRing;
    }
}
