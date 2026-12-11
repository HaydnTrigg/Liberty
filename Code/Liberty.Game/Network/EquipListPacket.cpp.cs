using System.Collections.Generic;

namespace Liberty.Game.Network;

public partial class PacketEquipList
{
    public void Copy(PacketEquipList other)
    {
        foreach (PacketEquipItem? source in other.items)
        {
            PacketEquipItem item = new PacketEquipItem();
            item.hardpoint = source!.hardpoint;
            item.archID = source.archID;
            item.status = source.status;
            item.count = source.count;
            item.id = source.id;
            item.equipped = source.equipped;
            item.temporary = source.temporary;
            items.Add(item);
        }
    }

    public void Add(PacketEquipItem? item)
    {
        items.Add(item);
    }
}

public partial class CDAPEquipListPacket
{
    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !SerializeList())
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!UnSerializeList())
        {
            return stream.error;
        }
        return EndRead(ref read);
    }

    protected bool SerializeList()
    {
        List<PacketEquipItem?> items = equipment.GetItems();
        if (!WriteUInt16((ushort)items.Count))
        {
            return false;
        }
        foreach (PacketEquipItem? item in items)
        {
            if (!WriteItem(item!))
            {
                return false;
            }
        }
        return true;
    }

    protected bool UnSerializeList()
    {
        ushort count = 0;
        if (!ReadUInt16(ref count))
        {
            return false;
        }
        for (ushort i = 0; i < count; i++)
        {
            PacketEquipItem item = new PacketEquipItem();
            if (!ReadItem(item))
            {
                return false;
            }
            equipment.Add(item);
        }
        return true;
    }
}

public partial class CDAPacket
{
    protected bool WriteItem(PacketEquipItem item)
    {
        byte[] hardpoint = TerminatedAnsi(item.hardpoint);
        return WriteInt32(item.count) &&
            WriteSingle(item.status) &&
            WriteUInt32(item.archID) &&
            WriteUInt16(item.id) &&
            WriteBool(item.equipped) &&
            WriteBool(item.temporary) &&
            WriteUInt16((ushort)hardpoint.Length) &&
            WriteBytes(hardpoint, (uint)hardpoint.Length);
    }

    protected bool ReadItem(PacketEquipItem item)
    {
        ushort hardpointLength = 0;
        return ReadInt32(ref item.count) &&
            ReadSingle(ref item.status) &&
            ReadUInt32(ref item.archID) &&
            ReadUInt16(ref item.id) &&
            ReadBool(ref item.equipped) &&
            ReadBool(ref item.temporary) &&
            ReadUInt16(ref hardpointLength) &&
            ReadTerminatedAnsi(ref item.hardpoint, hardpointLength);
    }
}
