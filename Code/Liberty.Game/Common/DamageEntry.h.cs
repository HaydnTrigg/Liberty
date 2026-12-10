
namespace Liberty.Game.Common;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 12)]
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

    [global::System.Runtime.InteropServices.FieldOffset(0)] public ushort subObj;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public float health;
    [global::System.Runtime.InteropServices.FieldOffset(8)] public DamageEntry.SubObjFate fate;
}
