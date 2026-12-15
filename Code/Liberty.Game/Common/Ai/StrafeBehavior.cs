namespace Liberty.Game.Common.Ai;

public class StrafeBehavior : Behavior
{
    protected bool CanStrafe(SpaceObject target)
    {
        if (TurnHelper.GetObjectType(target) is ObjectType.Fighter or ObjectType.Freighter or ObjectType.Gunboat)
        {
            return false;
        }
        if (Pilot.OwnShip.GetObjectType() is not (ObjectType.Fighter or ObjectType.Freighter or ObjectType.Gunboat))
        {
            return false;
        }
        if (target.GetVelocity().MagnitudeSquared() > 400.0f)
        {
            return false;
        }
        return true;
    }

    public float TurnDistance;
    public float RunAwayDistance;
    public Vector RunAwayDirection;
    public float NoseZ;
    public StrafeState StrafeState;
    public Vector StrafePosition;
    public float AttackThrottle;
    public float TurnThrottle;
    public readonly MoveIdea Move;
    public readonly FaceIdea Face;
    public readonly AfterburnerIdea Afterburner;

    protected override void Destruct()
    {
        Face.Delete();
        Move.Delete();
        base.Destruct();
    }

    public StrafeBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        StrafeState = StrafeState.NotStarted;
        Face = new(owner, pilot, manager);
        Move = new(owner, pilot, manager);
        Afterburner = new(owner, pilot, manager);
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        if (directive != null && Pilot.Surroundings.Find(((ShipAi.StrafeDirective)directive).Target) != null)
        {
            Directed = true;
            return true;
        }
        Directed = false;
        return false;
    }

    public override EvaluateResult Evaluate()
    {
        EvaluateResult status = EvaluateResult.Refused;
        if (Pilot.Formation.IsFollowing())
        {
            return status;
        }
        SpaceObject? target = Pilot.Targets.GetTarget();
        if (target != null && CanStrafe(target))
        {
            status = EvaluateResult.Allowed;
        }
        return status;
    }

    protected void SetStrafeState(StrafeState newState, SpaceObject target)
    {
        switch (newState)
        {
            case StrafeState.Approach:
            {
                StrafePosition = TurnHelper.GetCenter(target);
                Vector subtargetCenter = default;
                if (Pilot.OwnShip.GetSubtarget() != SubObjectIds.None &&
                    Pilot.RequiredShip.GetSubObjectCenterOfMass(Pilot.OwnShip.GetSubtarget(), ref subtargetCenter) == ObjectResult.Ok)
                {
                    Vector subtargetToTarget = target.GetCenterOfMass() - subtargetCenter;
                    subtargetToTarget.Normalize();
                    if (Vector.Dot(subtargetToTarget, Pilot.OwnShip.GetHeading()) > 0.2)
                    {
                        StrafePosition = subtargetCenter;
                    }
                }
                Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                Move.SetArriveDistance(1.0f);
                Move.SetTargetPosition(StrafePosition);
                Face.FacePosition(StrafePosition);
                break;
            }

            case StrafeState.RunAway:
            {
                Vector shipPosition = Pilot.RequiredShip.GetPosition();
                Vector targetPosition = target.GetPosition();
                float radius = TurnHelper.GetRadius(target);
                float distance = (shipPosition - targetPosition).Magnitude();
                Vector toTarget = targetPosition - shipPosition;
                toTarget.Normalize();
                if (distance < radius)
                {
                    RunAwayDirection = RandomPoints.InCone(toTarget, 0.0f, MathConstants.Pi / 20);
                }
                else
                {
                    RunAwayDirection = Vector.Cross(toTarget, new Vector(0.0f, 1.0f, 0.0f));
                    RunAwayDirection.Normalize();
                    RunAwayDirection = RandomPoints.InCone(RunAwayDirection, 0.0f, MathConstants.Pi / 9);
                }
                RunAwayDirection.Y = 0.0f;
                RunAwayDirection.Normalize();
                StrafePosition = RunAwayDirection * RunAwayDistance + shipPosition;
                Move.SetTargetPosition(StrafePosition);
                Face.FacePosition(StrafePosition);
                Move.SetArriveDistance((float)(Pilot.OwnShip.GetRadius() * 5.0));
                break;
            }
        }
        StrafeState = newState;
    }

    public override BehaviorStatus Update()
    {
        BehaviorStatus result = BehaviorStatus.Failed;
        SpaceObject? target = Pilot.Targets.GetTarget();
        if (target != null)
        {
            Move.SetTargetObject(target.GetId());
            if (!CanStrafe(target))
            {
                return Result = BehaviorStatus.Failed;
            }

            result = BehaviorStatus.Running;
            ref readonly Vector center = ref Pilot.OwnShip.GetCenter();
            switch (StrafeState)
            {
                case StrafeState.RunAway:
                {
                    Vector toTarget = target.GetPosition() - center;
                    float distanceSquared = toTarget.MagnitudeSquared();
                    float distance = FastMath.InverseSquareRoot(distanceSquared) * distanceSquared;
                    toTarget /= distance;
                    if (Vector.Dot(toTarget, -Pilot.OwnShip.GetTransform().Orientation.GetK()) < 0.0)
                    {
                        float limit = TurnHelper.GetRadius(target) + RunAwayDistance;
                        if (distance > limit)
                        {
                            SetStrafeState(StrafeState.Approach, target);
                        }
                    }
                    break;
                }

                case StrafeState.Approach:
                {
                    Move.SetThrottle(TurnHelper.GetAngle(Owner, target) < MathConstants.Pi / 8.0 ? AttackThrottle : TurnThrottle);
                    Vector nose = new Vector(0.0f, 0.0f, (float)(NoseZ * 1.2));
                    Vector rayStart = Pilot.OwnShip.GetTransform().RotateTranslate(nose);
                    Vector rayEnd = rayStart + -Pilot.OwnShip.GetTransform().Orientation.GetK() * 10000.0f;
                    PhysicsSystem.RayHit[] hits = Arrays.New<PhysicsSystem.RayHit>(1);
                    float distanceSquared;
                    if (PhysicsSystem.FindRayCollisions(Pilot.Manager.RequiredDatabase.RequiredSystem.GetId(), rayStart, rayEnd, hits) > 0)
                    {
                        distanceSquared = (rayStart - hits[0].Position).MagnitudeSquared();
                    }
                    else
                    {
                        distanceSquared = (center - target.GetPosition()).MagnitudeSquared();
                    }
                    if (FastMath.InverseSquareRoot(distanceSquared) * distanceSquared < TurnDistance)
                    {
                        SetStrafeState(StrafeState.RunAway, target);
                    }
                    result = BehaviorStatus.Committed;
                    break;
                }

                case StrafeState.NotStarted:
                    SetStrafeState(StrafeState.Approach, target);
                    break;
            }
            Move.Update(DeltaTime);
            Face.Update(DeltaTime);
        }
        return Result = result;
    }

    public override void Activate()
    {
        base.Activate();
        SetAvoidance(true);
        float time = 0.1f;
        float angle;
        do
        {
            angle = TurnHelper.GetAngularDistanceTraveled(Owner, 1.0f, 0.0f, 0.0f, time);
            time += 0.1f;
            if (time > 10.0)
            {
                break;
            }
        }
        while (angle <= MathConstants.Pi / 2.0);
        TurnDistance = (float)(TurnHelper.GetSpeed(Owner, 1.0f, MotionEstimate.ThrustEquipType.Normal) * (time + 1.0));
        Vector lowCorner = default, highCorner = default;
        Pilot.RequiredShip.GetArchetypeExtents(ref lowCorner, ref highCorner);
        NoseZ = lowCorner.Z;
        RunAwayDirection = -Pilot.OwnShip.GetOrientation().GetK();
        RunAwayDistance = Pilot.Personality.Strafe.StrafeRunAwayDistance;
        AttackThrottle = Pilot.Personality.Strafe.StrafeAttackThrottle;
        TurnThrottle = Pilot.Personality.Strafe.StrafeTurnThrottle;
        StrafeState = StrafeState.NotStarted;
    }

    public override void Deactivate()
    {
        Move.SetTargetObject(ObjectId.None);
        Move.Stop();
        Face.Stop();
        Afterburner.Stop();
        base.Deactivate();
    }
}
