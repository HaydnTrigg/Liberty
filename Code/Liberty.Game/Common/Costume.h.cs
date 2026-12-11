
namespace Liberty.Game.Common;

public partial struct Costume
{
    public Costume()
    {
        head = 0;
        body = 0;
        leftHand = 0;
        rightHand = 0;
    }

    public const int MAX_ACCESSORIES = 8;

    public static bool operator ==(Costume left, Costume right)
    {
        if (left.head != right.head || left.body != right.body || left.leftHand != right.leftHand || left.rightHand != right.rightHand ||
            left.accessories != right.accessories)
        {
            return false;
        }
        for (int i = 0; i < left.accessories; i++)
        {
            if (left.accessory[i] != right.accessory[i])
            {
                return false;
            }
        }
        return true;
    }

    public static bool operator !=(Costume left, Costume right)
    {
        return !(left == right);
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is Costume other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return global::System.HashCode.Combine(head, body, leftHand, rightHand, accessories);
    }

    public void add_accessory(uint id)
    {
        if (accessories >= MAX_ACCESSORIES)
        {
            throw new global::System.IndexOutOfRangeException();
        }
        uint[] added = new uint[accessories + 1];
        accessory.CopyTo(added);
        added[accessories] = id;
        accessoryIds = added;
    }

    public void set_accessories(global::System.ReadOnlySpan<uint> ids)
    {
        if (ids.Length > MAX_ACCESSORIES)
        {
            throw new global::System.IndexOutOfRangeException();
        }
        accessoryIds = ids.IsEmpty ? null : ids.ToArray();
    }

    public uint head;
    public uint body;
    public uint leftHand;
    public uint rightHand;
    private uint[]? accessoryIds;
    public readonly global::System.ReadOnlySpan<uint> accessory => accessoryIds;
    public readonly int accessories => accessoryIds?.Length ?? 0;
}
