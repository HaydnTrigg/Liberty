
namespace Liberty.Game.Common;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 52)]
public partial struct Costume
{
    public Costume()
    {
        head = 0;
        body = 0;
        leftHand = 0;
        rightHand = 0;
        accessories = 0;
    }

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

    public int add_accessory(uint id)
    {
        accessory[accessories] = id;
        return accessories++;
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public uint head;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public uint body;
    [global::System.Runtime.InteropServices.FieldOffset(8)] public uint leftHand;
    [global::System.Runtime.InteropServices.FieldOffset(12)] public uint rightHand;
    [global::System.Runtime.InteropServices.FieldOffset(16)] public Array8<uint> accessory;
    [global::System.Runtime.InteropServices.FieldOffset(48)] public int accessories;

}
