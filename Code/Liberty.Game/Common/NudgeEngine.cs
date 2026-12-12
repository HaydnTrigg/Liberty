namespace Liberty.Game.Common;

public class NudgeEngine : ISwitchableController
{
    protected virtual void Destruct()
    {
        ISwitchableController.Destruct(this);
        ControllerState.Delete();
    }

    public void Delete() => Destruct();

    public Vector GetNudgeVector()
    {
        return NudgeVector;
    }

    public bool IsActive()
    {
        return ((ISwitchableController)this).IsControllerEnabled() && Active;
    }

    protected const float NudgeChangeThreshold = 0.0001f;
    public Ship? Owner;
    public bool Active;
    public Vector NudgeVector;

    public SwitchableControllerState SwitchableControllerState { get; } = new();

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public NudgeEngine()
    {
        Owner = null;
        Active = false;
        NudgeVector = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void Activate(bool activate)
    {
        Active = activate;
    }

    public void SetOwner(Ship? ship)
    {
        Owner = ship;
    }

    public virtual void EnableController()
    {
        ((ISwitchableController)this).ControlObject(Owner);
    }

    public void SetNudgeVector(in Vector nudge)
    {
        if (NudgeVector.Equal(nudge, NudgeChangeThreshold))
        {
            return;
        }
        ((PhysicsSystem.IController)this).Wakeup();
        float length = nudge.Magnitude();
        NudgeVector = nudge;
        if (length > 1.0)
        {
            NudgeVector *= 1.0f / length;
        }
    }

    public virtual void Simulate(float delta)
    {
        if (IsActive() && NudgeVector.MagnitudeSquared() != 0.0f)
        {
            Vector force = Owner!.GetTransform().Rotate(NudgeVector);
            force *= Owner.ShipArchetype()!.NudgeForce;
            ((PhysicsSystem.IController)this).Push(force, delta);
        }
    }
}
