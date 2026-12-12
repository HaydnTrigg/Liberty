namespace Liberty.Game.Common.Ai;

public class FollowBehavior : BaseFollowerBehavior
{
    public float FollowDistance;
    public float OffsetLength;
    public float LookAheadTime;
    public float MaxRange;

    public FollowBehavior() : base()
    {
        InLane = false;
        LeftLane = false;
        FollowDistance = 150.0f;
        Offset = new Vector(0.0f, 0.0f, 0.0f);
        LeaderLeftSystem = false;
        LookAheadTime = 2.0f;
        MaxRange = 400.0f;
    }

    public override int Evaluate()
    {
        if (Directed && Leader.Get() != null)
        {
            return TurnHelper.IsReachable(Pilot.OwnShip, Leader.Get(), MaxRange) ? 1 : 0;
        }
        return 2;
    }

    public override int EvaluateForPlayer()
    {
        SpaceObject? target = null;
        Owner.GetTarget(ref target);
        if (target != null)
        {
            bool usingLane = false;
            Owner.IsUsingTradelane(ref usingLane);
            if (!usingLane && (TurnHelper.GetObjectType(target) & ObjectType.Ships) != 0)
            {
                return 1;
            }
        }
        return 2;
    }

    public override void Activate()
    {
        base.Activate();
        if (Leader.Get() != null)
        {
            Leader.Get().AddFollowFollower(Owner);
            Pilot.Formation.SetFollowLeader(Leader.Get());
        }
    }

    public override void Deactivate()
    {
        base.Deactivate();
        if (Leader.Get() != null)
        {
            Leader.Get().RemoveFollowFollower(Owner);
            Pilot.Formation.SetFollowLeader(null);
        }
    }

    public override void FlyToLeader()
    {
        if (Leader.Get() == null)
        {
            return;
        }
        Matrix3 leaderOrientation = TurnHelper.GetOrientation(Leader.Get());
        float range = FollowDistance;
        Vector center = TurnHelper.GetCenter(Leader.Get());
        Vector followPoint = default;
        bool behind = false;
        if (Offset.Equal(new Vector(0.0f, 0.0f, 0.0f), 0.0f))
        {
            Transform follow = Transform.Identity;
            if (Leader.Get().GenerateFollowOffset(Owner, ref follow))
            {
                followPoint = follow.Translation;
                leaderOrientation = follow.Orientation;
                range = 50.0f;
            }
            else
            {
                followPoint = leaderOrientation * Offset + center;
                behind = true;
            }
        }
        else
        {
            followPoint = leaderOrientation * Offset + center;
        }

        bool updateMatch = true;
        if (behind)
        {
            Match.SetTarget(Leader.Get(), range);
            Face.FaceObject(Leader.Get());
        }
        else
        {
            Match.SetTarget(Leader.Get(), followPoint);
            if (TurnHelper.GetDistance(Pilot.OwnShip, Leader.Get()) < OffsetLength + 100.0f)
            {
                float speed = TurnHelper.GetCurrentSpeed(Leader.Get());
                if (speed < 1.0f)
                {
                    speed = 1.0f;
                    updateMatch = false;
                    Match.SetKeepThrottle(false);
                    Match.Stop();
                    Match.SetKeepThrottle(KeepThrottle);
                }
                float along = TurnHelper.Project(Pilot.OwnShip.GetCenter() - followPoint, leaderOrientation.GetK()).Magnitude();
                Vector ahead = -leaderOrientation.GetK() * (speed * LookAheadTime + Pilot.OwnShip.GetRadius() + along);
                Face.FacePosition(followPoint + ahead);
            }
            else
            {
                Face.FacePosition(followPoint);
            }
        }
        if (updateMatch)
        {
            Match.Update(DeltaTime);
        }
        Face.Update(DeltaTime);
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        if (directive != null)
        {
            ShipAi.FollowDirective follow = (ShipAi.FollowDirective)directive;
            Leader.Set(Pilot.Surroundings.Find(follow.Target));
            if (Leader.Get() != null)
            {
                Offset = follow.Offset;
                OffsetLength = Offset.Magnitude();
                FollowDistance = follow.Distance;
                Owner.SetFollowOffset(Offset);
                Pilot.Formation.SetFollowLeader(Leader.Get());
                Directed = true;
                return true;
            }
            MaxRange = follow.MaxRange;
        }
        Directed = false;
        return false;
    }

    public override Vector GetLeaderOffset()
    {
        return TurnHelper.GetOrientation(Leader.Get()) * Offset;
    }
}
