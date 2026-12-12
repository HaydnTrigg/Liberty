namespace Liberty.Game.Common.Ai;

public class LaunchBehavior : Behavior
{
    public MoveIdea Move = new();
    public FaceIdea Face = new();
    public int LaunchState;
    public Watcher<SpaceObject> LaunchObject = new();
    public uint SystemId;
    public int Port;
    public bool Aligned;
    public float WaitTime;
    public float WaitTimer;
    public float ElapsedTime;
    public float MaxTime;
    public Vector MountOffset;
    public Csys Outer = new();
    public Csys Middle = new();
    public Csys Inner = new();
    public float FirstLegSpeedLimit;
    public bool HalfThrottleOut;
    public bool TurnAround;

    protected override void Destruct()
    {
        LaunchObject.Delete();
        Face.Delete();
        Move.Delete();
        base.Destruct();
    }

    public LaunchBehavior() : base()
    {
        LaunchState = 0;
        HalfThrottleOut = false;
        TurnAround = false;
        Port = 0;
        ElapsedTime = 0.0f;
        WaitTime = 3.5f;
        FirstLegSpeedLimit = 15.0f;
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Move.Initialize(Owner, Pilot, manager);
            Move.SetEngineMode(0);
            Face.Initialize(Owner, Pilot, manager);
            MaxTime = Pilot.OwnShip.IsPlayer() ? 15.0f : 60.0f;
        }
        return initialized;
    }

    public override void Activate()
    {
        base.Activate();
        SystemId = Database.GetSystem().GetId();
        Pilot.Weapons.EnableShield(false);
        LaunchState = 1;
        Aligned = false;
        WaitTimer = 0.0f;
        ElapsedTime = 0.0f;
        SetAvoidance(false, 3);
    }

    public override void Deactivate()
    {
        Move.Stop();
        Face.Stop();
        base.Deactivate();
        Pilot.Weapons.EnableShield(true);
        SetAvoidance(true, 3);
        Finished = true;
        Directed = false;
        Manager.SetBehaviorResult(8);
    }

    public override int Evaluate()
    {
        int status = Directed ? 0 : 2;
        if (Result == 2 || Result == 3)
        {
            status = 2;
        }
        return status;
    }

    public override int Update()
    {
        if (Owner == null || LaunchObject.Get() == null)
        {
            return Result = 3;
        }
        if (SystemId != Database.GetSystem().GetId())
        {
            return Result = 2;
        }
        if (ElapsedTime > MaxTime)
        {
            return Result = 3;
        }

        ElapsedTime += DeltaTime;
        switch (LaunchState)
        {
            case 1:
                if (WaitTimer > WaitTime)
                {
                    LaunchState = 2;
                }
                WaitTimer += DeltaTime;
                break;

            case 2:
            {
                Transform first = Transform.Identity, second = Transform.Identity, third = Transform.Identity;
                TerminalType type = TerminalType.None;
                float radius = 0.0f;
                LaunchObject.Get().GetDockHardpoints(Port, ref type, ref first, ref second, ref third, ref radius);
                Inner.Position = first.Translation;
                Inner.Orientation = first.Orientation;
                Middle.Position = second.Translation;
                Middle.Orientation = second.Orientation;
                Outer.Position = third.Translation;
                Outer.Orientation = third.Orientation;

                Vector mountPosition = default;
                Matrix3 mountOrientation = new Matrix3();
                if (Owner.GetHardpoint("hpmount", ref mountPosition, ref mountOrientation) == 0)
                {
                    MountOffset = Matrix3.TransposeMultiply(Pilot.OwnShip.GetOrientation(), mountPosition - Pilot.OwnShip.GetCenter());
                    Move.SetApproach(MountOffset);
                }
                LaunchState = 3;
                if (!FollowPort())
                {
                    return Result = 3;
                }
                break;
            }

            case 3:
                if (!FollowPort())
                {
                    return Result = 3;
                }
                break;

            case 4:
                if (Aligned)
                {
                    Move.SetArriveDistance(25.0f);
                    Move.SetEngineMode(0);
                    LaunchState = 5;
                }
                else
                {
                    Face.FaceOrientation(Middle.Orientation);
                    Face.Update(DeltaTime);
                    Move.SetTargetPosition(Middle.Position);
                    Move.SetArriveDistance(5.0f);
                    Move.SetEngineMode(1);
                    Move.SetSpeedLimit(FirstLegSpeedLimit);
                    Move.SetArrivalStyle(2);
                    if (Move.Update(DeltaTime) == 1)
                    {
                        Move.SetArriveDistance(15.0f);
                        LaunchState = 5;
                    }
                }
                break;

            case 5:
            {
                Face.FaceOrientation(Outer.Orientation);
                Face.Update(DeltaTime);
                Move.SetTargetPosition(Outer.Position);
                Move.SetArrivalStyle(2);
                int result = Move.Update(DeltaTime);
                Vector secondLeg = Outer.Position - Middle.Position;
                Vector pastOuter = Pilot.OwnShip.GetCenter() - Outer.Position;
                if (result == 1 || Vector.Dot(pastOuter, secondLeg) > 0.0f)
                {
                    Move.Stop();
                    Pilot.Weapons.EnableShield(true);
                    if (HalfThrottleOut)
                    {
                        Pilot.Thrust.SetThrottle(0.5f, ThrustManager.EngineThrottle);
                    }
                    if (TurnAround)
                    {
                        Outer.Orientation.YRotateRight(MathConstants.Pi);
                        LaunchState = 6;
                        break;
                    }
                    Finished = true;
                    Directed = false;
                    return Result = 2;
                }
                break;
            }

            case 6:
                Face.SetTolerance(MathConstants.Pi / 8.0f);
                Face.FaceOrientation(Outer.Orientation);
                if (Face.Update(DeltaTime) == 1)
                {
                    Finished = true;
                    Directed = false;
                    return Result = 2;
                }
                break;
        }
        return Result = 0;
    }

    private bool FollowPort()
    {
        if (Port >= 0)
        {
            ReadDockPath();
            LaunchState = 4;
        }
        else if (Port == -1)
        {
            LaunchState = 2;
        }
        else if (Port == -2)
        {
            Deactivate();
            return false;
        }
        return true;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        ShipAi.LaunchDirective launch = (ShipAi.LaunchDirective)directive;
        LaunchObject.Set(Pilot.Surroundings.Find(launch.Target));
        Port = launch.Index;
        if (LaunchObject.Get() != null)
        {
            Directed = true;
            Result = 1;
            return true;
        }
        Directed = false;
        return false;
    }

    public void ReadDockPath()
    {
        if (LaunchObject.Get() == null)
        {
            return;
        }

        TerminalType type = TerminalType.None;
        Transform first = Transform.Identity, second = Transform.Identity, third = Transform.Identity;
        float radius = 0.0f;
        LaunchObject.Get().GetDockHardpoints(Port, ref type, ref first, ref second, ref third, ref radius);
        Inner.Position = first.Translation;
        Inner.Orientation = first.Orientation;
        Middle.Position = second.Translation;
        Middle.Orientation = second.Orientation;
        Outer.Position = third.Translation;
        Outer.Orientation = third.Orientation;

        Vector firstLeg = TurnHelper.Normalized(Middle.Position - Inner.Position);
        Vector secondLeg = TurnHelper.Normalized(Outer.Position - Middle.Position);
        float straight = TurnHelper.ClampedDot(firstLeg, secondLeg);
        float facing = TurnHelper.ClampedDot(Middle.Orientation.GetK(), firstLeg);
        Vector sum = TurnHelper.Normalized(Inner.Orientation.GetK() + Middle.Orientation.GetK() + Outer.Orientation.GetK());
        float along = TurnHelper.ClampedDot(firstLeg, sum);
        Aligned = straight > 0.999 && facing > 0.99 && along > 0.9999;

        switch (type)
        {
            case TerminalType.Berth:
            case TerminalType.Ring:
            case TerminalType.Jump:
            case TerminalType.Airlock:
                if (type == TerminalType.Berth)
                {
                    HalfThrottleOut = true;
                }
                Inner.Orientation.YRotateRight(MathConstants.Pi);
                Middle.Orientation.YRotateRight(MathConstants.Pi);
                Outer.Orientation.YRotateRight(MathConstants.Pi);
                break;

            case TerminalType.Unnamed:
            case TerminalType.MoorSmall:
            case TerminalType.MoorMedium:
            case TerminalType.MoorLarge:
                Aligned = false;
                TurnAround = true;
                break;

            default:
                break;
        }
    }
}
