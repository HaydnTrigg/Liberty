namespace Liberty.Game.Server.Space;

public abstract class ServerFuseAction : FuseAction
{
    public ServerFuseAction()
    {
        Owner = null;
    }

    public ServerEquippedObject? Owner;

    protected internal ServerObject? FindInOwnerSystem(uint id)
    {
        if (Owner == null || Owner.StarSystem == null)
        {
            return null;
        }
        return Owner.StarSystem.Find(id, ObjectType.Ships);
    }

    protected internal uint GetInflictorPlayer(uint id)
    {
        ServerObject? inflictor = FindInOwnerSystem(id);
        return inflictor != null ? inflictor.CommonSimpleObject().GetOwnerPlayer() : 0;
    }

    internal static readonly CacheString s_randomName = new("random");

    internal static DamageList FuseDamage(uint inflictor, uint inflictorPlayer)
    {
        DamageList damage = new DamageList();
        damage.SetCause(DamageCause.Fuse);
        damage.SetInflictorId(inflictor);
        damage.SetInflictorOwnerPlayer(inflictorPlayer);
        return damage;
    }

    internal static bool IsRelative(string? value, bool ignoreCase)
    {
        return !string.Equals(value, "absolute", ignoreCase ? global::System.StringComparison.OrdinalIgnoreCase : global::System.StringComparison.Ordinal);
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
