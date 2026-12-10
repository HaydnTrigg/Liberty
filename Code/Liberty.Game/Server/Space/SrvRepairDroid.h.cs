
namespace Liberty.Game.Server;

public partial class SrvRepairDroid : ServerEquip
{
    public SrvRepairDroid(CEquip? equip, EqObj? owner) : base(equip, owner)
    {
        timer = 0.0f;
        target = SUBOBJ_ID_NONE;
    }

    public float timer;
    public ushort target;
}
