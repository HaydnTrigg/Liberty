
namespace Liberty.Game.Common;

public partial interface CPhysControllerEquip : PhySys.Controller
{
    CPhysControllerEquip_State CPhysControllerEquip_state { get; }

    ref bool enabled => ref CPhysControllerEquip_state.enabled;

    bool EnableController();

    bool IsControllerEnabled()
    {
        return IsControllerEnabled(this);
    }

    static bool IsControllerEnabled(CPhysControllerEquip self)
    {
        return self.enabled;
    }

    static void Destruct(CPhysControllerEquip self)
    {
        if (IsControllerEnabled(self))
        {
            DisableController(self);
        }
    }
}

public partial class CPhysControllerEquip_State
{
    public CPhysControllerEquip_State()
    {
        enabled = false;
    }

    public bool enabled;
}
