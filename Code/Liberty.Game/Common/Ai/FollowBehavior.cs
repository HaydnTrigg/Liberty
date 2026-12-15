namespace Liberty.Game.Common.Ai;

public class FollowBehavior : BaseFollowerBehavior
{
    public float FollowDistance;
    public float OffsetLength;
    public float LookAheadTime;
    public float MaxRange;

    public FollowBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        InLane = false;
        LeftLane = false;
        FollowDistance = 150.0f;
        Offset = new Vector(0.0f, 0.0f, 0.0f);
        LeaderLeftSystem = false;
        LookAheadTime = 2.0f;
        MaxRange = 400.0f;
    }

    public override EvaluateResult Evaluate()
    {
        if (Directed && Leader.Get() is { } leader)
        {
            return TurnHelper.IsReachable(Pilot.OwnShip, leader, MaxRange) ? EvaluateResult.Allowed : EvaluateResult.Required;
        }
        return EvaluateResult.Refused;
    }

    public override EvaluateResult EvaluateForPlayer()
    {
        SpaceObject? target = null;
        Owner.GetTarget(ref target);
        if (target != null)
        {
            bool usingLane = false;
            Owner.IsUsingTradelane(ref usingLane);
            if (!usingLane && TurnHelper.GetObjectType(target).IsShip)
            {
                return EvaluateResult.Allowed;
            }
        }
        return EvaluateResult.Refused;
    }

    public override void Activate()
    {
        base.Activate();
        if (Leader.Get() is { } leader)
        {
            leader.AddFollowFollower(Owner);
            Pilot.Formation.SetFollowLeader(leader);
        }
    }

    public override void Deactivate()
    {
        base.Deactivate();
        if (Leader.Get() is { } leader)
        {
            leader.RemoveFollowFollower(Owner);
            Pilot.Formation.SetFollowLeader(null);
        }
    }

    public override void FlyToLeader()
    {
        if (Leader.Get() is not { } leader)
        {
            return;
        }
        Matrix3 leaderOrientation = TurnHelper.GetOrientation(leader);
        float range = FollowDistance;
        Vector center = TurnHelper.GetCenter(leader);
        Vector followPoint = default;
        bool behind = false;
        if (Offset.Equal(new Vector(0.0f, 0.0f, 0.0f), 0.0f))
        {
            Transform follow = Transform.Identity;
            if (leader.GenerateFollowOffset(Owner, ref follow))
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
            Match.SetTarget(leader, range);
            Face.FaceObject(leader);
        }
        else
        {
            Match.SetTarget(leader, followPoint);
            if (TurnHelper.GetDistance(Pilot.OwnShip, leader) < OffsetLength + 100.0f)
            {
                float speed = TurnHelper.GetCurrentSpeed(leader);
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

    public override bool SetDirective(ShipAi.Operation directive)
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

    public override Vector GetLeaderOffset(SpaceObject leader)
    {
        return TurnHelper.GetOrientation(leader) * Offset;
    }
}
