using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public struct Costume
{
    public Costume()
    {
        Head = 0;
        Body = 0;
        LeftHand = 0;
        RightHand = 0;
    }

    [UnscopedRef]
    public ref uint Part(CostumePart part)
    {
        switch (part)
        {
            case CostumePart.Body:
                return ref Body;
            case CostumePart.Head:
                return ref Head;
            case CostumePart.LeftHand:
                return ref LeftHand;
            default:
                return ref RightHand;
        }
    }

    public const int MaxAccessories = 8;

    public static bool operator ==(Costume left, Costume right)
    {
        if (left.Head != right.Head || left.Body != right.Body || left.LeftHand != right.LeftHand || left.RightHand != right.RightHand ||
            left.AccessoryCount != right.AccessoryCount)
        {
            return false;
        }
        for (int accessoryIndex = 0; accessoryIndex < left.AccessoryCount; accessoryIndex++)
        {
            if (left.Accessories[accessoryIndex] != right.Accessories[accessoryIndex])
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
        return global::System.HashCode.Combine(Head, Body, LeftHand, RightHand, AccessoryCount);
    }

    public void AddAccessory(uint id)
    {
        if (AccessoryCount >= MaxAccessories)
        {
            throw new global::System.IndexOutOfRangeException();
        }
        uint[] added = new uint[AccessoryCount + 1];
        Accessories.CopyTo(added);
        added[AccessoryCount] = id;
        _accessoryIds = added;
    }

    public void SetAccessories(global::System.ReadOnlySpan<uint> ids)
    {
        if (ids.Length > MaxAccessories)
        {
            throw new global::System.IndexOutOfRangeException();
        }
        _accessoryIds = ids.IsEmpty ? null : ids.ToArray();
    }

    public uint Head;
    public uint Body;
    public uint LeftHand;
    public uint RightHand;
    private uint[]? _accessoryIds;
    public readonly global::System.ReadOnlySpan<uint> Accessories => _accessoryIds;
    public readonly int AccessoryCount => _accessoryIds?.Length ?? 0;

    public static bool IsEqual(in Costume first, in Costume second)
    {
        if (first.AccessoryCount != second.AccessoryCount)
        {
            return false;
        }
        bool equal = first.Head == second.Head && first.Body == second.Body && first.LeftHand == second.LeftHand && first.RightHand == second.RightHand;
        for (int accessoryIndex = 0; accessoryIndex < first.AccessoryCount; accessoryIndex++)
        {
            if (first.Accessories[accessoryIndex] != second.Accessories[accessoryIndex])
            {
                equal = false;
            }
        }
        return equal;
    }
}
