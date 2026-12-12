namespace Liberty.Game.Common;

public struct DamageEntry
{
    public enum SubObjectFate
    {
        Alive = 0,
        Destroyed = 1,
        Debris = 2,
        Disappear = 3,
        Loot = 4,
        LootSilent = 5,
    }

    public DamageEntry()
    {
        SubObjectId = SubObjectIds.None;
        Health = -1.0f;
        Fate = DamageEntry.SubObjectFate.Alive;
    }

    public DamageEntry(ushort subObjectId, float health, DamageEntry.SubObjectFate fate)
    {
        SubObjectId = subObjectId;
        Health = health;
        Fate = fate;
    }

    public ushort SubObjectId;
    public float Health;
    public DamageEntry.SubObjectFate Fate;

    public static bool operator ==(DamageEntry left, DamageEntry right)
    {
        return right.SubObjectId == left.SubObjectId && right.Health == left.Health && right.Fate == left.Fate;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is DamageEntry other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return SubObjectId;
    }

    public static bool operator !=(DamageEntry left, DamageEntry right)
    {
        return !(right == left);
    }
}
