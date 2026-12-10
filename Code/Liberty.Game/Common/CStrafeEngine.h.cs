
namespace Liberty.Game.Common;

public partial class CStrafeEngine : CPhysControllerEquip
{
    protected virtual void Destruct()
    {
        CPhysControllerEquip.Destruct(this);
        Controller_state.Delete();
    }

    public void Delete() => Destruct();

    public StrafeDir GetStrafe()
    {
        return strafe;
    }

    public void SetOwner(CShip? ship)
    {
        owner = ship;
    }

    public CShip? owner;
    public StrafeDir strafe;

    public CPhysControllerEquip_State CPhysControllerEquip_state { get; } = new();

    public PhySys.Controller_State Controller_state { get; } = new();
}
