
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
    public global::System.Collections.Generic.List<EquipDesc> jettisoned = new();
    public float jettisonTimer;
    public int openBays;
    public bool launchInvulnerable;
    public float pendingZoneDamage;
    public float zoneTime;
    public SubObjectID.EquipIdMaker equipIdMaker = new();
}
