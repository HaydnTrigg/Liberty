using System.Collections.Generic;

namespace Liberty.Game.Network;

public partial class PacketEquipItem
{
    public uint archID = 0;
    public int count = 0;
    public float status = 0.0f;
    public ushort id = 0;
    public bool equipped = false;
    public bool temporary = false;
    public string? hardpoint;
}

public partial class PacketEquipList
{
    public List<PacketEquipItem?> GetItems()
    {
        return items;
    }

    private List<PacketEquipItem?> items = new();
}

public partial class CDAPEquipListPacket : CDAPacket
{
    public PacketEquipList equipment = new();

}
