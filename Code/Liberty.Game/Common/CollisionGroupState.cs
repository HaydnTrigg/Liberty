namespace Liberty.Game.Common;

public struct CollisionGroupState
{
    public static bool operator ==(CollisionGroupState left, CollisionGroupState right)
    {
        return left.Id == right.Id;
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is CollisionGroupState other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return Id;
    }

    public static bool operator !=(CollisionGroupState left, CollisionGroupState right)
    {
        return left.Id != right.Id;
    }

    public ushort Id;
    public float Health;
}
