using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Liberty.Game.Common;

public class DamageList
{
    public bool IsDestroyed()
    {
        return Destroyed;
    }

    public bool IsInflictorAPlayer()
    {
        return InflictorOwnerPlayer != ClientId.None;
    }

    public List<DamageEntry> DamageEntries = [];
    public bool Destroyed;
    public DamageCause Cause;
    public ObjectId InflictorId;
    public ClientId InflictorOwnerPlayer;

    public DamageList Clone()
    {
        DamageList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(DamageList other)
    {
        if (other != this)
        {
            DamageEntries.Clear();
            DamageEntries.AddRange(other.DamageEntries);
        }
        Destroyed = other.Destroyed;
        Cause = other.Cause;
        InflictorId = other.InflictorId;
        InflictorOwnerPlayer = other.InflictorOwnerPlayer;
    }

    public static string? DamageCauseToString()
    {
        return "???";
    }

    public float GetHitPointsLeft(ushort subObjectId)
    {
        foreach (DamageEntry entry in DamageEntries)
        {
            if (entry.SubObjectId == subObjectId)
            {
                return entry.Health;
            }
        }
        return -1.0f;
    }

    public void AddDamageEntry(ushort subObjectId, float health, DamageEntry.SubObjectFate fate)
    {
        bool found = false;
        foreach (ref DamageEntry entry in CollectionsMarshal.AsSpan(DamageEntries))
        {
            if (entry.SubObjectId == subObjectId)
            {
                entry.Health = health < entry.Health ? health : entry.Health;
                entry.Fate = entry.Fate < fate ? fate : entry.Fate;
                found = true;
                break;
            }
        }
        if (!found)
        {
            DamageEntries.Add(new DamageEntry(subObjectId, health, fate));
        }
        if (subObjectId == SubObjectIds.Root && health <= 0.0f)
        {
            Destroyed = true;
        }
    }
}
