
namespace Liberty.Game.Common;

public partial class CETradeLaneEquip : CInternalEquip
{
    public CETradeLaneEquip(CEqObj? owner, ushort id, Archetype.TradeLaneEquip? archetype, bool temporary) : base(EquipType.TRADE_LANE_EQUIP, owner, id, archetype, temporary)
    {
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }
}
