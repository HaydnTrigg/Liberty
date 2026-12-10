
namespace Liberty.Game.Common;

public partial class CNudgeEngine : CPhysControllerEquip
{
    protected virtual void Destruct()
    {
        CPhysControllerEquip.Destruct(this);
        Controller_state.Delete();
    }

    public void Delete() => Destruct();

    public Vector GetNudgeVec()
    {
        return nudgeVec;
    }

    public bool IsActive()
    {
        return ((CPhysControllerEquip)this).IsControllerEnabled() && active;
    }

    protected const float NUDGE_CHANGE_THRESHOLD = 0.0001f;
    public CShip? owner;
    public bool active;
    public Vector nudgeVec;

    public CPhysControllerEquip_State CPhysControllerEquip_state { get; } = new();

    public PhySys.Controller_State Controller_state { get; } = new();
}
