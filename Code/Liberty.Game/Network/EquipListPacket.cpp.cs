using static Liberty.Game.Network.EquipListPacket_cpp;

namespace Liberty.Game.Network;

public partial class PacketEquipList
{
    protected virtual void Destruct()
    {
        foreach (PacketEquipItem? item in items)
        {
            item!.Delete();
        }
    }

    public void Delete() => Destruct();

    public void Copy(PacketEquipList other)
    {
        foreach (PacketEquipItem? source in other.items)
        {
            PacketEquipItem item = new PacketEquipItem();
            item.hardpointLength = source!.hardpointLength;
            item.archID = source.archID;
            item.status = source.status;
            item.count = source.count;
            item.id = source.id;
            item.equipped = source.equipped;
            item.unknown0F = source.unknown0F;
            if (item.hardpointLength > 0 && source.hardpoint != null)
            {
                item.hardpoint = new byte[item.hardpointLength + 1];
                new global::System.Span<byte>(source.hardpoint, 0, item.hardpointLength).CopyTo(item.hardpoint);
            }
            items.push_back(item);
        }
    }

    public void Add(PacketEquipItem? item)
    {
        items.push_back(item);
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

    public void SetEquipment(PacketEquipList list)
    {
        equipment.Copy(list);
    }

    public void GetEquipment(PacketEquipList list)
    {
        list.Copy(equipment);
    }

    protected bool SerializeList()
    {
        StdList<PacketEquipItem?> items = equipment.GetItems();
        if (!Write<ushort>((ushort)items.size()))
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
        if (!Read<ushort>(ref count))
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
        return Write<int>(item.count) &&
            Write<float>(item.status) &&
            Write<uint>(item.archID) &&
            Write<ushort>(item.id) &&
            Write<bool>(item.equipped) &&
            Write<bool>(item.unknown0F) &&
            Write<ushort>(item.hardpointLength) &&
            WriteBytes(item.hardpoint, item.hardpointLength);
    }

    protected bool ReadItem(PacketEquipItem item)
    {
        return Read<int>(ref item.count) &&
            Read<float>(ref item.status) &&
            Read<uint>(ref item.archID) &&
            Read<ushort>(ref item.id) &&
            Read<bool>(ref item.equipped) &&
            Read<bool>(ref item.unknown0F) &&
            Read<ushort>(ref item.hardpointLength) &&
            ReadArray(ref item.hardpoint, item.hardpointLength);
    }
}

internal static partial class EquipListPacket_cpp
{
}
