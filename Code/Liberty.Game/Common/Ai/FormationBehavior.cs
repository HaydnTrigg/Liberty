using Liberty.Game.Server.Space;

namespace Liberty.Game.Common.Ai;

public class FormationBehavior : BaseFollowerBehavior
{
    public float LookAheadDistance;
    public float CruiseLookAheadDistance;
    public bool Turning;
    public Vector TurnInput;

    public FormationBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        LeftLane = false;
        InLane = false;
        Turning = false;
        LookAheadDistance = 200.0f;
        CruiseLookAheadDistance = 500.0f;
    }

    public override EvaluateResult Evaluate()
    {
        EvaluateResult status = EvaluateResult.Refused;
        if (LeaderLeftSystem)
        {
            status = EvaluateResult.Allowed;
        }
        if (Pilot.Formation.GetFollowLeader() == null)
        {
            Leader.Set(Pilot.Formation.GetLeader());
        }
        else
        {
            Leader.Set(null);
        }
        if (Leader.Get() != null)
        {
            status = EvaluateResult.Allowed;
        }
        return status;
    }

    public override EvaluateResult EvaluateForPlayer()
    {
        SpaceObject? target = null;
        Owner.GetTarget(ref target);
        Ship? ship = Ship.Cast(Owner.GetCommonObject());
        uint groupId = ship != null ? ship.PlayerGroupId : 0;
        if (target != null)
        {
            bool usingLane = false;
            Owner.IsUsingTradelane(ref usingLane);
            if (!usingLane && CanFollow(Owner, target) && TurnHelper.GetObjectType(target).IsShip)
            {
                Ship? targetShip = Ship.Cast(target.GetCommonObject());
                if (ship == null || targetShip == null || !targetShip.Player || (groupId != 0 && targetShip.PlayerGroupId == groupId))
                {
                    Vector toTarget = target.GetPosition() - Pilot.OwnShip.GetCenter();
                    if (toTarget.MagnitudeSquared() <= 25000000.0f)
                    {
                        float attitude = 0.0f;
                        target.GetAttitudeTowards(ref attitude, Owner);
                        if (attitude > Reputation.HostileReputation)
                        {
                            return EvaluateResult.Allowed;
                        }
                    }
                }
            }
        }
        return EvaluateResult.Refused;
    }

    public override void Activate()
    {
        base.Activate();
        Owner.GetFormationOffset(ref Offset);
        if (Pilot.OwnShip.IsPlayer())
        {
            KeepThrottle = true;
            Match.SetKeepThrottle(true);
            Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
        }
        Turning = false;
    }

    public override void Deactivate()
    {
        base.Deactivate();
        if (Pilot.OwnShip.IsPlayer())
        {
            Pilot.Formation.Leave();
            ObjectId id = Owner.GetId();
            Owner.RequestCancel(ShipRequest.Formation, id);
        }
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        Directed = true;
        return true;
    }

    public override void FlyToLeader()
    {
        Leader.Set(Pilot.Formation.GetLeader());
        if (Leader.Get() is not { } leader)
        {
            return;
        }
        Matrix3 leaderOrientation = TurnHelper.GetOrientation(leader);
        Vector center = TurnHelper.GetCenter(leader);
        Owner.GetFormationOffset(ref Offset);
        Vector leaderOffset = new Vector(0.0f, 0.0f, 0.0f);
        leader.GetFormationOffset(ref leaderOffset);
        Vector origin = center - leaderOrientation * leaderOffset;
        Vector formationPoint = leaderOrientation * Offset + origin;
        Vector leaderHeading = TurnHelper.GetHeading(leader);
        bool cruise = false;
        bool charging = false;
        Owner.IsCruiseActive(ref cruise, ref charging);
        float ahead = cruise && !charging ? CruiseLookAheadDistance : LookAheadDistance;
        float lookAhead = 0.0f;
        if (Vector.Dot(leaderHeading, Pilot.OwnShip.GetHeading()) > 0.0f)
        {
            lookAhead = Pilot.OwnShip.GetRadius() + ahead;
            if (lookAhead < 0.0f)
            {
                lookAhead = 0.0f;
            }
        }
        Vector lookOffset = Offset;
        lookOffset.Z -= lookAhead;
        Face.FacePosition(leaderOrientation * lookOffset + origin);
        if (Pilot.Surroundings.RollActive())
        {
            Face.SetUpDirection(new Vector(0.0f, 0.0f, 1.0f));
        }
        if (Turning)
        {
            Face.Turn(TurnInput);
            Move.SetDirection(-Pilot.OwnShip.GetOrientation().GetK());
        }
        Face.Update(DeltaTime);
        Match.SetTarget(leader, formationPoint);
        Match.Update(DeltaTime);
    }

    public override Vector GetLeaderOffset(SpaceObject leader)
    {
        Vector offset = new Vector(0.0f, 0.0f, 0.0f);
        Owner.GetFormationOffset(ref offset);
        return TurnHelper.GetOrientation(leader) * offset;
    }

    public override void UpdateDirection(in Vector direction)
    {
        if (direction.MagnitudeSquared() > 0.0f)
        {
            Turning = true;
            TurnHelper.GetInputTurnThrottle(Manager, direction, ref TurnInput);
            TurnInput.Z = -direction.Z;
        }
        else
        {
            Turning = false;
        }
    }
}
