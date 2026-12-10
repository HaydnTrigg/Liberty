
namespace Liberty.Game.Network;

public partial class PacketEquipItem
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public uint archID = 0;
    public int count = 0;
    public float status = 0.0f;
    public ushort id = 0;
    public bool equipped = false;
    public bool unknown0F = false;
    public ushort hardpointLength = 0;
    public byte[]? hardpoint;
}

public partial class PacketEquipList
{
    public StdList<PacketEquipItem?> GetItems()
    {
        return items;
    }

    private StdList<PacketEquipItem?> items = new();
}

public partial class CDAPEquipListPacket : CDAPacket
{
    public PacketEquipList equipment = new();

    protected override void Destruct()
    {
        equipment.Delete();
        base.Destruct();
    }
}
