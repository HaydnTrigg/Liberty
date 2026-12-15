using System.Collections.Generic;

namespace Liberty.Game.Network;

public class EquipmentListPacket : Packet
{
    public PacketEquipList Equipment = new();

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !SerializeList())
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!DeserializeList())
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }

    protected bool SerializeList()
    {
        List<PacketEquipItem> items = Equipment.GetItems();
        if (!WriteUInt16((ushort)items.Count))
        {
            return false;
        }
        foreach (PacketEquipItem item in items)
        {
            if (!WriteEquipItem(item))
            {
                return false;
            }
        }
        return true;
    }

    protected bool DeserializeList()
    {
        ushort count = 0;
        if (!ReadUInt16(ref count))
        {
            return false;
        }
        for (ushort itemIndex = 0; itemIndex < count; itemIndex++)
        {
            PacketEquipItem item = new PacketEquipItem();
            if (!ReadEquipItem(item))
            {
                return false;
            }
            Equipment.Add(item);
        }
        return true;
    }
}
