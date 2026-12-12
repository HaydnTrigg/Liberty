using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Liberty.Game.Common;

public class DamageList
{
    public DamageList()
    {
        Destroyed = false;
        Cause = DamageCause.Unknown;
        InflictorId = 0;
        InflictorOwnerPlayer = 0;
    }

    public DamageCause GetCause()
    {
        return Cause;
    }

    public uint GetInflictorId()
    {
        return InflictorId;
    }

    public uint GetInflictorOwnerPlayer()
    {
        return InflictorOwnerPlayer;
    }

    public bool IsDestroyed()
    {
        return Destroyed;
    }

    public bool IsInflictorAPlayer()
    {
        return InflictorOwnerPlayer != 0;
    }

    public void SetCause(DamageCause newCause)
    {
        Cause = newCause;
    }

    public void SetDestroyed(bool newDestroyed)
    {
        Destroyed = newDestroyed;
    }

    public void SetInflictorId(uint id)
    {
        InflictorId = id;
    }

    public void SetInflictorOwnerPlayer(uint player)
    {
        InflictorOwnerPlayer = player;
    }

    public List<DamageEntry> DamageEntries = [];
    public bool Destroyed;
    public DamageCause Cause;
    public uint InflictorId;
    public uint InflictorOwnerPlayer;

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
