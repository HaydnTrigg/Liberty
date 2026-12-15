using System;

namespace Liberty.Game.Common.Ai;

public class LaunchBehavior : Behavior
{
    private const int GiveUpPort = -2;

    public readonly MoveIdea Move;
    public readonly FaceIdea Face;
    public LaunchStep LaunchState;
    public Watcher<SpaceObject> LaunchObject = new();
    public SystemId SystemId;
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

    public LaunchBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        LaunchState = LaunchStep.None;
        HalfThrottleOut = false;
        TurnAround = false;
        Port = 0;
        ElapsedTime = 0.0f;
        WaitTime = 3.5f;
        FirstLegSpeedLimit = 15.0f;
        Move = new(owner, pilot, manager);
        Move.SetEngineMode(MoveEngine.Main);
        Face = new(owner, pilot, manager);
        MaxTime = Pilot.OwnShip.IsPlayer() ? 15.0f : 60.0f;
    }

    public override void Activate()
    {
        base.Activate();
        SystemId = Manager.RequiredDatabase.RequiredSystem.GetId();
        Pilot.Weapons.EnableShield(false);
        LaunchState = LaunchStep.Wait;
        Aligned = false;
        WaitTimer = 0.0f;
        ElapsedTime = 0.0f;
        SetAvoidance(false);
    }

    public override void Deactivate()
    {
        Move.Stop();
        Face.Stop();
        base.Deactivate();
        Pilot.Weapons.EnableShield(true);
        SetAvoidance(true);
        Finished = true;
        Directed = false;
        Manager.SetBehaviorResult(BehaviorType.Launch);
    }

    public override EvaluateResult Evaluate()
    {
        EvaluateResult status = Directed ? EvaluateResult.Required : EvaluateResult.Refused;
        if (Result == BehaviorStatus.Finished || Result == BehaviorStatus.Failed)
        {
            status = EvaluateResult.Refused;
        }
        return status;
    }

    public override BehaviorStatus Update()
    {
        if (LaunchObject.Get() is not { } launchObject)
        {
            return Result = BehaviorStatus.Failed;
        }
        if (SystemId != Manager.RequiredDatabase.RequiredSystem.GetId())
        {
            return Result = BehaviorStatus.Finished;
        }
        if (ElapsedTime > MaxTime)
        {
            return Result = BehaviorStatus.Failed;
        }

        ElapsedTime += DeltaTime;
        switch (LaunchState)
        {
            case LaunchStep.Wait:
                if (WaitTimer > WaitTime)
                {
                    LaunchState = LaunchStep.ReadPath;
                }
                WaitTimer += DeltaTime;
                break;

            case LaunchStep.ReadPath:
            {
                Transform first = Transform.Identity, second = Transform.Identity, third = Transform.Identity;
                TerminalType type = TerminalType.None;
                float radius = 0.0f;
                launchObject.GetDockHardpoints(Port, ref type, ref first, ref second, ref third, ref radius);
                Inner.Position = first.Translation;
                Inner.Orientation = first.Orientation;
                Middle.Position = second.Translation;
                Middle.Orientation = second.Orientation;
                Outer.Position = third.Translation;
                Outer.Orientation = third.Orientation;

                Vector mountPosition = default;
                Matrix3 mountOrientation = new Matrix3();
                if (Owner.GetHardpoint("hpmount", ref mountPosition, ref mountOrientation) == ObjectResult.Ok)
                {
                    MountOffset = Matrix3.TransposeMultiply(Pilot.OwnShip.GetOrientation(), mountPosition - Pilot.OwnShip.GetCenter());
                    Move.SetApproach(MountOffset);
                }
                LaunchState = LaunchStep.FollowPort;
                if (!FollowPort())
                {
                    return Result = BehaviorStatus.Failed;
                }
                break;
            }

            case LaunchStep.FollowPort:
                if (!FollowPort())
                {
                    return Result = BehaviorStatus.Failed;
                }
                break;

            case LaunchStep.FirstLeg:
                if (Aligned)
                {
                    Move.SetArriveDistance(25.0f);
                    Move.SetEngineMode(MoveEngine.Main);
                    LaunchState = LaunchStep.SecondLeg;
                }
                else
                {
                    Face.FaceOrientation(Middle.Orientation);
                    Face.Update(DeltaTime);
                    Move.SetTargetPosition(Middle.Position);
                    Move.SetArriveDistance(5.0f);
                    Move.SetEngineMode(MoveEngine.Nudge);
                    Move.SetSpeedLimit(FirstLegSpeedLimit);
                    Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                    if (Move.Update(DeltaTime) == IdeaStatus.Done)
                    {
                        Move.SetArriveDistance(15.0f);
                        LaunchState = LaunchStep.SecondLeg;
                    }
                }
                break;

            case LaunchStep.SecondLeg:
            {
                Face.FaceOrientation(Outer.Orientation);
                Face.Update(DeltaTime);
                Move.SetTargetPosition(Outer.Position);
                Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
                IdeaStatus result = Move.Update(DeltaTime);
                Vector secondLeg = Outer.Position - Middle.Position;
                Vector pastOuter = Pilot.OwnShip.GetCenter() - Outer.Position;
                if (result == IdeaStatus.Done || Vector.Dot(pastOuter, secondLeg) > 0.0f)
                {
                    Move.Stop();
                    Pilot.Weapons.EnableShield(true);
                    if (HalfThrottleOut)
                    {
                        Pilot.Thrust.SetThrottle(0.5f, ThrottleType.Engine);
                    }
                    if (TurnAround)
                    {
                        Outer.Orientation.YRotateRight(MathConstants.Pi);
                        LaunchState = LaunchStep.TurnAround;
                        break;
                    }
                    Finished = true;
                    Directed = false;
                    return Result = BehaviorStatus.Finished;
                }
                break;
            }

            case LaunchStep.TurnAround:
                Face.SetTolerance(MathConstants.Pi / 8.0f);
                Face.FaceOrientation(Outer.Orientation);
                if (Face.Update(DeltaTime) == IdeaStatus.Done)
                {
                    Finished = true;
                    Directed = false;
                    return Result = BehaviorStatus.Finished;
                }
                break;
        }
        return Result = BehaviorStatus.Committed;
    }

    private bool FollowPort()
    {
        if (Port >= 0)
        {
            ReadDockPath();
            LaunchState = LaunchStep.FirstLeg;
        }
        else if (Port == -1)
        {
            LaunchState = LaunchStep.ReadPath;
        }
        else if (Port == GiveUpPort)
        {
            Deactivate();
            return false;
        }
        return true;
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        ShipAi.LaunchDirective launch = (ShipAi.LaunchDirective)directive;
        LaunchObject.Set(Pilot.Surroundings.Find(launch.Target));
        Port = launch.Index;
        if (LaunchObject.Get() != null)
        {
            Directed = true;
            Result = BehaviorStatus.Running;
            return true;
        }
        Directed = false;
        return false;
    }

    public void ReadDockPath()
    {
        if (LaunchObject.Get() is not { } launchObject)
        {
            return;
        }

        TerminalType type = TerminalType.None;
        Transform first = Transform.Identity, second = Transform.Identity, third = Transform.Identity;
        float radius = 0.0f;
        launchObject.GetDockHardpoints(Port, ref type, ref first, ref second, ref third, ref radius);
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
