
namespace Liberty.Game.Common;
using static Liberty.Game.Common.DamageList_cpp;

public partial struct DamageEntry
{
    public static bool operator ==(DamageEntry left, DamageEntry right)
    {
        return right.subObj == left.subObj && right.health == left.health && right.fate == left.fate;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is DamageEntry other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return subObj;
    }

    public static bool operator !=(DamageEntry left, DamageEntry right)
    {
        return !(right == left);
    }

    public static bool operator <(DamageEntry left, DamageEntry right)
    {
        return right.subObj < left.subObj;
    }

    public static bool operator >(DamageEntry left, DamageEntry right)
    {
        return right.subObj > left.subObj;
    }

    public static string? FateToString(DamageEntry.SubObjFate arg0)
    {
        return "???";
    }
}

public partial class DamageList
{
    public static string? DmgCauseToString(DamageCause arg0)
    {
        return "???";
    }

    public float get_hit_pts_left(ushort sub_obj)
    {
        foreach (DamageEntry entry in damageEntries)
        {
            if (entry.subObj == sub_obj)
            {
                return entry.health;
            }
        }
        return -1.0f;
    }

    public void add_damage_entry(ushort sub_obj, float hit_pts, DamageEntry.SubObjFate fate)
    {
        bool found = false;
        foreach (ref DamageEntry entry in damageEntries)
        {
            if (entry.subObj == sub_obj)
            {
                entry.health = hit_pts < entry.health ? hit_pts : entry.health;
                entry.fate = entry.fate < fate ? fate : entry.fate;
                found = true;
                break;
            }
        }
        if (!found)
        {
            damageEntries.push_back(new DamageEntry(sub_obj, hit_pts, fate));
        }
        if (sub_obj == SUBOBJ_ID_ROOT && hit_pts <= 0.0f)
        {
            destroyed = true;
        }
    }
}

internal static partial class DamageList_cpp
{
}
