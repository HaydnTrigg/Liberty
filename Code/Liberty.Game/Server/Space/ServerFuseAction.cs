namespace Liberty.Game.Server.Space;

public abstract class ServerFuseAction : FuseAction
{
    public ServerFuseAction()
    {
        Owner = null;
    }

    public ServerEquippedObject? Owner;

    protected internal ServerEquippedObject RequiredOwner => Owner ?? throw new System.InvalidOperationException("The fuse action acts on no object.");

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
