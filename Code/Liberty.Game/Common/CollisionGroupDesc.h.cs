
namespace Liberty.Game.Common;

public partial struct CollisionGroupDesc
{
    public static bool operator ==(CollisionGroupDesc left, CollisionGroupDesc right)
    {
        return left.id == right.id;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is CollisionGroupDesc other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return id;
    }

    public static bool operator !=(CollisionGroupDesc left, CollisionGroupDesc right)
    {
        return left.id != right.id;
    }

    public ushort id;
    public float health;
}
