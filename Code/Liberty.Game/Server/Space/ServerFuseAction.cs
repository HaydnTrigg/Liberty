using System;

namespace Liberty.Game.Server.Space;

public abstract class ServerFuseAction : FuseAction
{
    public ServerFuseAction()
    {
    }

    public ServerEquippedObject? Owner;

    protected internal ServerEquippedObject RequiredOwner => Owner ?? throw new InvalidOperationException("The fuse action acts on no object.");

    protected internal ServerObject? FindInOwnerSystem(ObjectId id)
    {
        if (Owner == null || Owner.StarSystem == null)
        {
            return null;
        }
        return Owner.StarSystem.Find(id, ObjectTypeSet.Ships);
    }

    protected internal ClientId GetInflictorPlayer(ObjectId id)
    {
        ServerObject? inflictor = FindInOwnerSystem(id);
        return inflictor != null ? inflictor.CommonSimpleObject().GetOwnerPlayer() : ClientId.None;
    }

    internal static readonly CacheString s_randomName = new("random");

    internal static DamageList FuseDamage(ObjectId inflictor, ClientId inflictorPlayer)
    {
        DamageList damage = new DamageList();
        damage.Cause = DamageCause.Fuse;
        damage.InflictorId = inflictor;
        damage.InflictorOwnerPlayer = inflictorPlayer;
        return damage;
    }

    internal static bool IsRelative(string? value, bool ignoreCase)
    {
        return !string.Equals(value, "absolute", ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    internal static void ReadFate(string? value, ref DamageEntry.SubObjectFate fate, bool loot)
    {
        if (string.CompareOrdinal(value, "debris") == 0)
        {
            fate = DamageEntry.SubObjectFate.Debris;
        }
        else if (string.CompareOrdinal(value, "disappear") == 0)
        {
            fate = DamageEntry.SubObjectFate.Disappear;
        }
        else if (loot && string.CompareOrdinal(value, "loot") == 0)
        {
            fate = DamageEntry.SubObjectFate.LootSilent;
        }
    }
}
