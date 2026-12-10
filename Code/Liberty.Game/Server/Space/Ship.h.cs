
namespace Liberty.Game.Server;

public partial class Ship : EqObj
{
    public CShip? cship()
    {
        return (CShip?)CBase_state.cobj;
    }

    public uint jumpGate;
    public float jumpTimer;
    public bool requestPending;
    public IObjAffect.RequestCB? requestCallback;
    public StdList<EquipDesc> jettisoned = new(() => new EquipDesc());
    public float jettisonTimer;
    public int openBays;
    public object? data;
    public bool launchInvulnerable;
    public float pendingZoneDamage;
    public float zoneTime;
    public SubObjectID.EquipIdMaker equipIdMaker = new();
}
