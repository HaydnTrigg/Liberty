namespace Liberty.Game.Network;

public class PacketCostume
{
    public PacketCostume CopyFrom(in Costume other)
    {
        Head = other.Head;
        Body = other.Body;
        LeftHand = other.LeftHand;
        RightHand = other.RightHand;
        AccessoryCount = (uint)other.AccessoryCount;
        Accessories = new uint[other.AccessoryCount];
        for (int accessoryIndex = 0; accessoryIndex < other.AccessoryCount; accessoryIndex++)
        {
            Accessories[accessoryIndex] = other.Accessories[accessoryIndex];
        }
        return this;
    }

    public uint Head = 0;
    public uint Body = 0;
    public uint LeftHand = 0;
    public uint RightHand = 0;
    public uint AccessoryCount = 0;
    public uint[] Accessories = [];

    internal static PacketCostume? CopyOf(PacketCostume? source)
    {
        if (source == null)
        {
            return null;
        }

        PacketCostume copy = new PacketCostume();
        copy.Body = source.Body;
        copy.Head = source.Head;
        copy.RightHand = source.RightHand;
        copy.LeftHand = source.LeftHand;
        copy.AccessoryCount = source.AccessoryCount;
        if (copy.AccessoryCount > 0)
        {
            copy.Accessories = new uint[copy.AccessoryCount];
            for (uint accessoryIndex = 0; accessoryIndex < copy.AccessoryCount; accessoryIndex++)
            {
                copy.Accessories[accessoryIndex] = source.Accessories[accessoryIndex];
            }
        }
        return copy;
    }
}
