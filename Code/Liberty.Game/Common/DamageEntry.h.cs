
namespace Liberty.Game.Common;

public partial struct DamageEntry
{
    public enum SubObjFate
    {
        SOF_ALIVE = 0,
        SOF_DESTROYED = 1,
        SOF_DEBRIS = 2,
        SOF_DISAPPEAR = 3,
        SOF_LOOT = 4,
        SOF_LOOT_SILENT = 5,
    }

    public DamageEntry()
    {
        subObj = SUBOBJ_ID_NONE;
        health = -1.0f;
        fate = DamageEntry.SubObjFate.SOF_ALIVE;
    }

    public DamageEntry(ushort sub_obj, float hit_pts, DamageEntry.SubObjFate sub_obj_fate)
    {
        subObj = sub_obj;
        health = hit_pts;
        fate = sub_obj_fate;
    }

    public ushort subObj;
    public float health;
    public DamageEntry.SubObjFate fate;
}
