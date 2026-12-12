namespace Liberty.Game.Common.Ai;

public class StrafeBehavior : Behavior
{
    protected bool CanStrafe(SpaceObject? target)
    {
        if ((TurnHelper.GetObjectType(target) & (ObjectType.Fighter | ObjectType.Freighter | ObjectType.Gunboat)) != 0)
        {
            return false;
        }
        if ((Pilot.OwnShip.GetObjectType() & (ObjectType.Fighter | ObjectType.Freighter | ObjectType.Gunboat)) == 0)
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
    public int StrafeState;
    public Vector StrafePosition;
    public float AttackThrottle;
    public float TurnThrottle;
    public MoveIdea Move = new();
    public FaceIdea Face = new();
    public AfterburnerIdea Afterburner = new();

    protected override void Destruct()
    {
        Face.Delete();
        Move.Delete();
        base.Destruct();
    }

    public StrafeBehavior() : base()
    {
        StrafeState = 2;
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Face.Initialize(ship, pilotState, manager);
            Move.Initialize(ship, pilotState, manager);
            Afterburner.Initialize(ship, pilotState, manager);
            StrafeState = 2;
        }
        return initialized;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        if (directive != null && Pilot.Surroundings.Find(((ShipAi.StrafeDirective)directive).Target) != null)
        {
            Directed = true;
            return true;
        }
        Directed = false;
        return false;
    }

    public override int Evaluate()
    {
        int status = 2;
        if (Pilot.Formation.IsFollowing())
        {
            return status;
        }
        SpaceObject? target = Pilot.Targets.GetTarget();
        if (target != null && CanStrafe(target))
        {
            status = 1;
        }
        return status;
    }

    protected void SetStrafeState(int newState, SpaceObject? target)
    {
        switch (newState)
        {
            case 0:
            {
                StrafePosition = TurnHelper.GetCenter(target);
                Vector subtargetCenter = default;
                if (Pilot.OwnShip.GetSubtarget() != SubObjectIds.None &&
                    Pilot.Ship.Get().GetSubObjectCenterOfMass(Pilot.OwnShip.GetSubtarget(), ref subtargetCenter) == 0)
                {
                    Vector subtargetToTarget = target.GetCenterOfMass() - subtargetCenter;
                    subtargetToTarget.Normalize();
                    if (Vector.Dot(subtargetToTarget, Pilot.OwnShip.GetHeading()) > 0.2)
                    {
                        StrafePosition = subtargetCenter;
                    }
                }
                Move.SetArrivalStyle(2);
                Move.SetArriveDistance(1.0f);
                Move.SetTargetPosition(StrafePosition);
                Face.FacePosition(StrafePosition);
                break;
            }

            case 1:
            {
                Vector shipPosition = Pilot.Ship.Get().GetPosition();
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

    public override int Update()
    {
        int result = 3;
        SpaceObject? target = Pilot.Targets.GetTarget();
        if (target != null)
        {
            Move.SetTargetObject(target.GetId());
            if (!CanStrafe(target))
            {
                return Result = 3;
            }

            result = 1;
            ref readonly Vector center = ref Pilot.OwnShip.GetCenter();
            switch (StrafeState)
            {
                case 1:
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
                            SetStrafeState(0, target);
                        }
                    }
                    break;
                }

                case 0:
                {
                    Move.SetThrottle(TurnHelper.GetAngle(Owner, target) < MathConstants.Pi / 8.0 ? AttackThrottle : TurnThrottle);
                    Vector nose = new Vector(0.0f, 0.0f, (float)(NoseZ * 1.2));
                    Vector rayStart = Pilot.OwnShip.GetTransform().RotateTranslate(nose);
                    Vector rayEnd = rayStart + -Pilot.OwnShip.GetTransform().Orientation.GetK() * 10000.0f;
                    PhysicsSystem.RayHit[] hits = Arrays.New<PhysicsSystem.RayHit>(1);
                    float distanceSquared;
                    if (PhysicsSystem.FindRayCollisions(Pilot.Manager.Database.GetSystem().GetId(), rayStart, rayEnd, hits) > 0)
                    {
                        distanceSquared = (rayStart - hits[0].Position).MagnitudeSquared();
                    }
                    else
                    {
                        distanceSquared = (center - target.GetPosition()).MagnitudeSquared();
                    }
                    if (FastMath.InverseSquareRoot(distanceSquared) * distanceSquared < TurnDistance)
                    {
                        SetStrafeState(1, target);
                    }
                    result = 0;
                    break;
                }

                case 2:
                    SetStrafeState(0, target);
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
        SetAvoidance(true, 3);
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
        TurnDistance = (float)(TurnHelper.GetSpeed(Owner, 1.0f, 1) * (time + 1.0));
        Vector lowCorner = default, highCorner = default;
        Pilot.Ship.Get().GetArchetypeExtents(ref lowCorner, ref highCorner);
        NoseZ = lowCorner.Z;
        RunAwayDirection = -Pilot.OwnShip.GetOrientation().GetK();
        RunAwayDistance = Pilot.Personality.Strafe.StrafeRunAwayDistance;
        AttackThrottle = Pilot.Personality.Strafe.StrafeAttackThrottle;
        TurnThrottle = Pilot.Personality.Strafe.StrafeTurnThrottle;
        StrafeState = 2;
    }

    public override void Deactivate()
    {
        Move.SetTargetObject(0);
        Move.Stop();
        Face.Stop();
        Afterburner.Stop();
        base.Deactivate();
    }
}
