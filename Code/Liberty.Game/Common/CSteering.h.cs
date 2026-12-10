
namespace Liberty.Game.Common;

public partial class CSteering : CPhysControllerEquip
{
    protected virtual void Destruct()
    {
        CPhysControllerEquip.Destruct(this);
        Controller_state.Delete();
    }

    public void Delete() => Destruct();

    public ref readonly Vector GetAxisThrottle()
    {
        return ref axisThrottle;
    }

    public bool IsActive()
    {
        return ((CPhysControllerEquip)this).IsControllerEnabled() && active;
    }

    protected const float AXIS_CHANGE_THRESHOLD = 1e-6f;
    public CShip? owner;
    public bool active;
    public Vector axisThrottle;

    public CPhysControllerEquip_State CPhysControllerEquip_state { get; } = new();

    public PhySys.Controller_State Controller_state { get; } = new();
}
