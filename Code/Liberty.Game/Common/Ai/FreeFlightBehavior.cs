namespace Liberty.Game.Common.Ai;

public class FreeFlightBehavior : GotoBehavior
{
    public override EvaluateResult EvaluateForPlayer()
    {
        return EvaluateResult.Allowed;
    }

    public FreeFlightBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
    }

    public override void Activate()
    {
        ResetUpdateState();
        Directed = true;
        FirstUpdate = true;
        Move.SetThrustAngle(MathConstants.Pi);
        ArriveDistance = 0.0f;
        Move.SetArriveDistance(0.0f);
        Move.SetArrivalStyle(ArrivalStyle.KeepMoving);
        SetAvoidance(Pilot.Thrust.GetAutoAvoidance());
        GotoMode = GotoType.Position;
        Turning = true;
        TurnInput = new Vector(0.0f, 0.0f, 0.0f);
        Owner.GetThrottle(ref PlayerThrottle);
        Owner.IsCruiseActive(ref PlayerCruise);
        if (PlayerThrottle < 0.0f)
        {
            PlayerThrottle = 1.0f;
            BrakeReverse = true;
        }
        else
        {
            BrakeReverse = false;
        }
        TargetPosition = new Vector(1000000.0f, 1000000.0f, 1000000.0f);
    }

    public override void Deactivate()
    {
        ClearPathfindTarget();
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        Finished = false;
        Directed = true;
        TurnInput = new Vector(0.0f, 0.0f, 0.0f);
        PlayerThrottle = 0.0f;
        PlayerCruise = false;
        return true;
    }

    public override void UpdateEngageEngine(bool engage)
    {
        EngineEngaged = engage;
        PlayerCruise = false;
    }
}
