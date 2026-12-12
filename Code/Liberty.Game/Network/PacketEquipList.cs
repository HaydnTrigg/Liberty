using System.Collections.Generic;

namespace Liberty.Game.Network;

public class PacketEquipList
{
    public List<PacketEquipItem?> GetItems()
    {
        return _items;
    }

    private List<PacketEquipItem?> _items = new();

    public void AppendCopies(PacketEquipList other)
    {
        foreach (PacketEquipItem? source in other._items)
        {
            PacketEquipItem item = new PacketEquipItem();
            item.Hardpoint = source!.Hardpoint;
            item.ArchetypeId = source.ArchetypeId;
            item.Status = source.Status;
            item.Count = source.Count;
            item.SubObjectId = source.SubObjectId;
            item.Equipped = source.Equipped;
            item.Temporary = source.Temporary;
            _items.Add(item);
        }
    }

    public void Add(PacketEquipItem? item)
    {
        _items.Add(item);
    }
}
