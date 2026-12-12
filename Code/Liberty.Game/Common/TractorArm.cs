namespace Liberty.Game.Common;

public class TractorArm
{
    public enum ArmMode
    {
        Off = 0,

        Reaching = 1,

        Holding = 2,
    }

    public TractorFailureCode GetErrorCode()
    {
        return ErrorCode;
    }

    public bool IsOn()
    {
        return (int)Mode != 0;
    }

    public Loot? GetTarget()
    {
        return Target.Get();
    }

    protected const float AcquireDelay = 1.0f;

    public TractorEquip? Tractor;
    public TractorArm.ArmMode Mode;
    public Watcher<Loot> Target = new();

    public Vector Reach;

    public float HoldTimeLeft;
    public TractorFailureCode ErrorCode;

    public TractorArm(TractorEquip? owner)
    {
        Tractor = owner;
        Mode = ArmMode.Off;
        Reach = new Vector(0.0f, 0.0f, 0.0f);
        HoldTimeLeft = 0.0f;
        ErrorCode = TractorFailureCode.Ok;
    }

    protected virtual void Destruct()
    {
        TurnOff();
        Target.Delete();
    }

    public void Delete() => Destruct();

    public void Update(float delta)
    {
        if (Mode == ArmMode.Off)
        {
            return;
        }
        TractorFailureCode code = Tractor!.VerifyTarget(GetTarget());
        if (code != TractorFailureCode.Ok)
        {
            ErrorCode = code;
            Tractor.Notify(INotify.Event.TractorArmFailed, this);
            TurnOff();
            return;
        }

        switch (Mode)
        {
            case ArmMode.Reaching:
            {
                Vector source = Tractor.GetSourcePosition();
                Vector targetPosition = GetTarget()!.GetPosition();
                Vector stepVector = targetPosition - (source + Reach);
                float step = delta * Tractor.TractorArchetype()!.ReachSpeed;
                float distanceSquared = stepVector.MagnitudeSquared();
                if (distanceSquared > step * step)
                {
                    stepVector *= step / (float)global::System.Math.Sqrt(distanceSquared);
                    Reach += stepVector;
                }
                else
                {
                    Reach = targetPosition - source;
                    Tractor.Notify(INotify.Event.TractorArmHolding, this);
                    Mode = ArmMode.Holding;
                    HoldTimeLeft = AcquireDelay;
                }
                break;
            }
            case ArmMode.Holding:
                HoldTimeLeft -= delta;
                if (HoldTimeLeft < 0.0f)
                {
                    Tractor.Notify(INotify.Event.TractoredLootArrived, this);
                }
                break;
            default:
                break;
        }
    }

    public void TurnOff()
    {
        Target.Set(null);
        Mode = ArmMode.Off;
        Reach = default;
        HoldTimeLeft = 0.0f;
        ErrorCode = TractorFailureCode.Ok;
    }

    public void SetTarget(Loot? loot)
    {
        Target.Set(loot);
        Reach = default;
        HoldTimeLeft = 0.0f;
        Mode = ArmMode.Reaching;
        ErrorCode = TractorFailureCode.Ok;
    }

    public Vector GetTipPosition()
    {
        switch (Mode)
        {
            case ArmMode.Reaching:
                return Tractor!.GetSourcePosition() + Reach;
            case ArmMode.Holding:
                if (GetTarget() != null)
                {
                    return GetTarget()!.GetPosition();
                }
                return Tractor!.GetSourcePosition();
            default:
                return Tractor!.GetSourcePosition();
        }
    }
}
