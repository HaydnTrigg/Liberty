
namespace Liberty.Game.Common;

public partial class CEEngine : CInternalEquip, CPhysControllerEquip
{
    public bool IsCruiseEngaged()
    {
        return cruiseEngaged;
    }

    public float GetCruiseChargeTime()
    {
        return EngineArch()!.cruiseChargeTime;
    }

    public float GetCruiseChargeTimeElapsed()
    {
        return cruiseChargeTimeElapsed;
    }

    public StdVector<ExhaustNozzleInfo> NozzleInfos()
    {
        return nozzles;
    }

    public StdVector<ExhaustNozzleInfo> nozzles = new(() => new ExhaustNozzleInfo());
    public float lastThrottle;
    public float unknown48;
    public float cruiseAccelTimeElapsed;
    public float cruiseChargeTimeElapsed;
    public bool cruiseEngaged;

    public CPhysControllerEquip_State CPhysControllerEquip_state { get; } = new();

    public PhySys.Controller_State Controller_state { get; } = new();
}
