namespace Liberty.Game.Content.MetaBehaviors;

public class MetaBehaviorRoute
{
    public MetaBehaviorRoute()
    {
        Type = ArrivalMethod.None;
        Ring = ObjectId.None;
        NextRing = ObjectId.None;
        Home = ObjectId.None;
    }

    public class PatrolStretch
    {
        public PatrolStretch()
        {
            Path = null;
            PathEnd = -1;
            PathStart = -1;
            PathDirection = PathDirection.None;
        }

        public SystemPatrolPath? Path;
        public int PathEnd;
        public int PathStart;
        public PathDirection PathDirection;
    }

    public ArrivalMethod Type;
    public ObjectId Ring;
    public ObjectId NextRing;
    public ObjectId Home;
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
