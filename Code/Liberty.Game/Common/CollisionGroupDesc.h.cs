
namespace Liberty.Game.Common;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 8)]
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

    public static bool operator <(CollisionGroupDesc left, CollisionGroupDesc right)
    {
        return left.id < right.id;
    }

    public static bool operator >(CollisionGroupDesc left, CollisionGroupDesc right)
    {
        return left.id > right.id;
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public ushort id;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public float health;
}
