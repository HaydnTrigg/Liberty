namespace Liberty.Game.Network;

public class PacketEquipItem
{
    public ArchetypeId ArchetypeId = ArchetypeId.None;
    public int Count = 0;
    public float Status = 0.0f;
    public ushort SubObjectId = 0;
    public bool Equipped = false;
    public bool Temporary = false;
    public string? Hardpoint;

    public static void SetHardpoint(PacketEquipItem item, string hardpoint)
    {
        item.Hardpoint = Packet.AnsiText(hardpoint);
    }

    public static PacketEquipItem FromEquipmentItem(EquipmentItem description)
    {
        PacketEquipItem item = new PacketEquipItem();

        item.ArchetypeId = description.GetArchetypeId();
        item.Count = description.GetCount();
        item.Status = description.GetStatus();
        item.SubObjectId = description.GetId();
        item.Equipped = description.IsEquipped();
        if (!description.IsInternal())
        {
            SetHardpoint(item, description.GetHardpoint());
        }
        return item;
    }

    public static void ToEquipmentItem(EquipmentItem description, PacketEquipItem item)
    {
        description.SetArchetypeId(item.ArchetypeId);
        description.SetCount(item.Count);
        description.SetStatus(item.Status);
        description.SetId(item.SubObjectId);
        description.SetEquipped(item.Equipped);
        if (item.Hardpoint != null)
        {
            description.SetHardpoint(item.Hardpoint);
        }
        else
        {
            description.MakeInternal();
        }
    }
}
