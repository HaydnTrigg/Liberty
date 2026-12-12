namespace Liberty.Game.Content;

public class GuideWaypoint
{
    public GuideWaypoint()
    {
        Kind = 1;
        StartRing = 0;
        EndRing = 0;
    }

    public GuideWaypoint(in Vector start, in Vector end)
    {
        Kind = 1;
        Start = start;
        End = end;
        StartRing = 0;
        EndRing = 0;
    }

    public int Kind;

    public Vector Start;

    public Vector End;

    public uint StartRing;

    public uint EndRing;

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
