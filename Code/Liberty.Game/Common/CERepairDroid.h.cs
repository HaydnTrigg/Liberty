
namespace Liberty.Game.Common;

public partial class CERepairDroid : CInternalEquip
{
    public override float GetHitPoints()
    {
        return hit_points;
    }

    protected float hit_points;
}
