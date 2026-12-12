namespace Liberty.Game.Content.MetaBehaviors;

public class MetaBehaviorRoute
{
    public MetaBehaviorRoute()
    {
        Type = 0;
        Ring = 0;
        NextRing = 0;
        Home = 0;
    }

    public class PatrolStretch
    {
        public PatrolStretch()
        {
            Path = null;
            PathEnd = -1;
            PathStart = -1;
            PathDirection = 0;
        }

        public SystemPatrolPath? Path;
        public int PathEnd;
        public int PathStart;
        public int PathDirection;
    }

    public int Type;
    public uint Ring;
    public uint NextRing;
    public uint Home;
    public MetaBehaviorRoute.PatrolStretch Patrol = new();

    public void CopyFrom(MetaBehaviorRoute other)
    {
        Type = other.Type;
        Ring = other.Ring;
        NextRing = other.NextRing;
        Home = other.Home;
        Patrol.Path = other.Patrol.Path;
        Patrol.PathEnd = other.Patrol.PathEnd;
        Patrol.PathStart = other.Patrol.PathStart;
        Patrol.PathDirection = other.Patrol.PathDirection;
    }
}
