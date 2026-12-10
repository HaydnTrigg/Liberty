
namespace Liberty.Game.Network;

public static partial class Globals
{
    public static void SetHardpoint(PacketEquipItem item, string? hardpoint)
    {
        byte[] text = CRuntime.Ansi(hardpoint!);
        int length = text.Length + 1;

        item.hardpointLength = (ushort)length;
        item.hardpoint = new byte[length];
        text.CopyTo(item.hardpoint, 0);
    }

    public static PacketEquipItem? NewPacketEquipItem(EquipDesc desc)
    {
        PacketEquipItem item = new PacketEquipItem();

        item.archID = desc.get_arch_id();
        item.count = desc.get_count();
        item.status = desc.get_status();
        item.id = desc.get_id();
        item.equipped = desc.is_equipped();
        if (!desc.is_internal())
        {
            SetHardpoint(item, desc.get_hardpoint());
        }
        return item;
    }

    public static void GetEquipDesc(EquipDesc desc, PacketEquipItem item)
    {
        desc.set_arch_id(item.archID);
        desc.set_count(item.count);
        desc.set_status(item.status);
        desc.set_id(item.id);
        desc.set_equipped(item.equipped);
        if (item.hardpointLength > 0)
        {
            desc.set_hardpoint(CRuntime.FromAnsi(item.hardpoint));
        }
        else
        {
            desc.make_internal();
        }
    }
}
