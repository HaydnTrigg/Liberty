global using static Liberty.Game.Common.DamageCause;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public enum DamageCause
{
    DC_UNKNOWN = 0,
    DC_COLLISION = 1,
    DC_GUN = 2,
    DC_EXPLOSION = 4,
    DC_MISSILE = 5,
    DC_CRUISE_DISRUPTOR = 6,
    DC_MINE = 7,
    DC_SUICIDE = 8,
    DC_NON_COMBAT = 16,
    DC_REPAIR = 17,
    DC_REPAIR_KIT = 18,
    DC_SHIELD_BATTERY = 19,
    DC_DECAY = 20,
    DC_FUSE = 21,
    DC_TRACTOR = 22,
    DC_DRAIN_SHIELDS = 23,
    DC_ADMIN = 24,
    DC_STATE = 25,
    DC_RECOVERY = 26,
}

public partial class DamageList
{
    public DamageList()
    {
        destroyed = false;
        cause = DC_UNKNOWN;
        inflictorID = 0;
        inflictorOwnerPlayer = 0;
    }

    public DamageCause get_cause()
    {
        return cause;
    }

    public uint get_inflictor_id()
    {
        return inflictorID;
    }

    public uint get_inflictor_owner_player()
    {
        return inflictorOwnerPlayer;
    }

    public bool is_destroyed()
    {
        return destroyed;
    }

    public bool is_inflictor_a_player()
    {
        return inflictorOwnerPlayer != 0;
    }

    public void set_cause(DamageCause new_cause)
    {
        cause = new_cause;
    }

    public void set_destroyed(bool new_destroyed)
    {
        destroyed = new_destroyed;
    }

    public void set_inflictor_id(uint id)
    {
        inflictorID = id;
    }

    public void set_inflictor_owner_player(uint player)
    {
        inflictorOwnerPlayer = player;
    }

    public List<DamageEntry> damageEntries = [];
    public bool destroyed;
    public DamageCause cause;
    public uint inflictorID;
    public uint inflictorOwnerPlayer;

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
            damageEntries.Clear();
            damageEntries.AddRange(other.damageEntries);
        }
        destroyed = other.destroyed;
        cause = other.cause;
        inflictorID = other.inflictorID;
        inflictorOwnerPlayer = other.inflictorOwnerPlayer;
    }
}
