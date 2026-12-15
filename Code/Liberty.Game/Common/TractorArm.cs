using System;
using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class TractorArm
{
    public enum ArmMode
    {
        Off,

        Reaching,

        Holding,
    }

    public TractorFailureCode GetErrorCode()
    {
        return ErrorCode;
    }

    public bool IsOn()
    {
        return Mode != ArmMode.Off;
    }

    public Loot? GetTarget()
    {
        return Target.Get();
    }

    private Loot RequiredTarget => Target.Get() ?? throw new InvalidOperationException("The tractor arm has no loot.");

    protected const float AcquireDelay = 1.0f;

    public TractorEquip Tractor;
    public TractorArm.ArmMode Mode;
    public Watcher<Loot> Target = new();

    public Vector Reach;

    public float HoldTimeLeft;
    public TractorFailureCode ErrorCode;

    public TractorArm(TractorEquip owner)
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
        TractorFailureCode code = Tractor.VerifyTarget(GetTarget());
        if (code != TractorFailureCode.Ok)
        {
            ErrorCode = code;
            Tractor.Notify(new TractorArmFailedNotification(this));
            TurnOff();
            return;
        }

        switch (Mode)
        {
            case ArmMode.Reaching:
            {
                Vector source = Tractor.GetSourcePosition();
                Vector targetPosition = RequiredTarget.GetPosition();
                Vector stepVector = targetPosition - (source + Reach);
                float step = delta * Tractor.TractorArchetype().ReachSpeed;
                float distanceSquared = stepVector.MagnitudeSquared();
                if (distanceSquared > step * step)
                {
                    stepVector *= step / (float)global::System.Math.Sqrt(distanceSquared);
                    Reach += stepVector;
                }
                else
                {
                    Reach = targetPosition - source;
                    Tractor.Notify(new TractorArmHoldingNotification(this));
                    Mode = ArmMode.Holding;
                    HoldTimeLeft = AcquireDelay;
                }
                break;
            }
            case ArmMode.Holding:
                HoldTimeLeft -= delta;
                if (HoldTimeLeft < 0.0f)
                {
                    Tractor.Notify(new TractoredLootArrivedNotification(this));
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
                return Tractor.GetSourcePosition() + Reach;
            case ArmMode.Holding:
                if (GetTarget() is { } loot)
                {
                    return loot.GetPosition();
                }
                return Tractor.GetSourcePosition();
            default:
                return Tractor.GetSourcePosition();
        }
    }
}
