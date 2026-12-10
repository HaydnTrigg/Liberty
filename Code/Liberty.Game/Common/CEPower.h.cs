
namespace Liberty.Game.Common;

public partial class CEPower : CInternalEquip
{
    public float GetChargeRate()
    {
        return IsDestroyed() ? 0.0f : PowerArch()!.chargeRate;
    }

    public float GetCapacity()
    {
        return IsDestroyed() ? 0.0f : PowerArch()!.capacity;
    }

    public float GetThrustChargeRate()
    {
        return IsDestroyed() ? 0.0f : PowerArch()!.thrustChargeRate;
    }

    public float GetThrustCapacity()
    {
        return IsDestroyed() ? 0.0f : PowerArch()!.thrustCapacity;
    }

    protected Archetype.Power? PowerArch()
    {
        return (Archetype.Power?)archetype;
    }
}
