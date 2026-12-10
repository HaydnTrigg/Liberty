using static Liberty.Game.Network.CreateObjectPacket_cpp;

namespace Liberty.Game.Network;

public partial class CDAPCreateObjectPacket
{
    protected override void Destruct()
    {
        damage.Delete();
        equipment.Delete();
        costume.Delete();
        base.Destruct();
    }

    protected bool SerializeObject()
    {
        float hits = (float)hitPoints;
        int maxHits = Archetype.GetArchMaxHitPts(archID);
        byte health = (byte)(maxHits != 0 ? PackFraction((double)hits / maxHits) : 0);

        byte accessories = (byte)costume.accessories;
        if (!Write<uint>(id) ||
            !Write<ushort>(Archetype.LargeIDToSmallID(archID)) ||
            !Write<uint>(unknown28) ||
            !Write<int>(rep) ||
            !Write<uint>(costume.body) ||
            !Write<uint>(costume.head) ||
            !Write<byte>(accessories) ||
            !WriteBytes<uint>(costume.accessory, costume.accessories * sizeof(uint)) ||
            !Write<uint>(voiceID) ||
            !Write<PacketVector>(pos) ||
            !Write<sbyte>(PackUnit(dir.x)) ||
            !Write<sbyte>(PackUnit(dir.y)) ||
            !Write<sbyte>(PackUnit(dir.z)) ||
            !Write<sbyte>(PackUnit(dir.w)) ||
            !Write<byte>(health))
        {
            return false;
        }

        if (SinglePlayer() && !Write<uint>(unknown6C))
        {
            return false;
        }

        StdList<PacketEquipItem?> items = equipment.GetItems();
        if (!Write<ushort>((ushort)items.size()))
        {
            return false;
        }
        foreach (PacketEquipItem? item in items)
        {
            byte flags = 0;
            byte hardpointID = 0;
            if (item!.equipped)
            {
                flags |= EQUIP_ITEM_EQUIPPED;
            }
            if (item.unknown0F)
            {
                flags |= EQUIP_ITEM_UNKNOWN0F;
            }
            if (item.count > 255)
            {
                flags |= EQUIP_ITEM_COUNT_INT;
            }
            if (item.id > 255)
            {
                flags |= EQUIP_ITEM_ID_SHORT;
            }
            if (item.hardpoint == null)
            {
                flags |= EQUIP_ITEM_INTERNAL;
            }
            else
            {
                hardpointID = (byte)GetHardpointID(CRuntime.FromAnsi(item.hardpoint));
                if (hardpointID == 0)
                {
                    flags |= EQUIP_ITEM_HARDPOINT_NAME;
                }
            }
            if (item.count == 1)
            {
                flags |= EQUIP_ITEM_ONE;
            }
            if (item.status == 1.0f)
            {
                flags |= EQUIP_ITEM_FULL_STATUS;
            }

            if (!Write<byte>(flags))
            {
                return false;
            }

            if ((flags & EQUIP_ITEM_ONE) == 0)
            {
                bool written = (flags & EQUIP_ITEM_COUNT_INT) != 0
                    ? Write<int>(item.count)
                    : Write<byte>((byte)item.count);
                if (!written)
                {
                    return false;
                }
            }

            if ((flags & EQUIP_ITEM_FULL_STATUS) == 0 && !Write<byte>(PackFraction(item.status)))
            {
                return false;
            }

            if (!Write<ushort>(Archetype.LargeIDToSmallID(item.archID)))
            {
                return false;
            }

            bool idWritten = (flags & EQUIP_ITEM_ID_SHORT) != 0
                ? Write<ushort>(item.id)
                : Write<byte>((byte)item.id);
            if (!idWritten)
            {
                return false;
            }

            if ((flags & EQUIP_ITEM_INTERNAL) == 0)
            {
                bool hardpointWritten = (flags & EQUIP_ITEM_HARDPOINT_NAME) != 0
                    ? Write<byte>((byte)item.hardpointLength) && WriteBytes(item.hardpoint, item.hardpointLength)
                    : Write<byte>(hardpointID);
                if (!hardpointWritten)
                {
                    return false;
                }
            }
        }

        if (!Write<byte>((byte)groups.size()))
        {
            return false;
        }
        foreach (CollisionGroupDesc group in groups)
        {
            if (!Write<byte>((byte)group.id) ||
                !Write<byte>(PackFraction(group.health)))
            {
                return false;
            }
        }

        if (SinglePlayer())
        {
            if (!Write<uint>((uint)damage.damageEntries.size()))
            {
                return false;
            }
            foreach (DamageEntry entry in damage.damageEntries)
            {
                if (!Write<ushort>(entry.subObj) ||
                    !Write<uint>((uint)entry.fate) ||
                    !Write<float>(entry.health))
                {
                    return false;
                }
            }
        }
        return true;
    }

    protected bool UnSerializeObject()
    {
        ushort smallID = 0;
        byte accessories = 0;
        if (!Read<uint>(ref id) ||
            !Read<ushort>(ref smallID))
        {
            return false;
        }
        archID = Archetype.SmallIDToLargeID(smallID);

        costume.leftHand = 0;
        costume.rightHand = 0;
        if (!Read<uint>(ref unknown28) ||
            !Read<int>(ref rep) ||
            !Read<uint>(ref costume.body) ||
            !Read<uint>(ref costume.head) ||
            !Read<byte>(ref accessories))
        {
            return false;
        }
        costume.accessories = accessories;
        if (accessories > 0)
        {
            if (!ReadArray(ref costume.accessory, accessories))
            {
                return false;
            }
        }

        sbyte x = 0, y = 0, z = 0, w = 0;
        byte health = 0;
        if (!Read<uint>(ref voiceID) ||
            !Read<PacketVector>(ref pos) ||
            !Read<sbyte>(ref x) ||
            !Read<sbyte>(ref y) ||
            !Read<sbyte>(ref z) ||
            !Read<sbyte>(ref w) ||
            !Read<byte>(ref health))
        {
            return false;
        }
        dir.x = UnpackUnit(x);
        dir.y = UnpackUnit(y);
        dir.z = UnpackUnit(z);
        dir.w = UnpackUnit(w);
        hitPoints = (int)PacketTruncate(Archetype.GetArchMaxHitPts(archID) * UnpackFraction(health));

        if (SinglePlayer() && !Read<uint>(ref unknown6C))
        {
            return false;
        }

        ushort count = 0;
        if (!Read<ushort>(ref count))
        {
            return false;
        }
        for (ushort i = 0; i < count; i++)
        {
            PacketEquipItem item = new PacketEquipItem();

            byte flags = 0;
            if (!Read<byte>(ref flags))
            {
                return false;
            }
            item.unknown0F = (flags & EQUIP_ITEM_UNKNOWN0F) != 0;
            item.equipped = (flags & EQUIP_ITEM_EQUIPPED) != 0;

            if ((flags & EQUIP_ITEM_ONE) != 0)
            {
                item.count = 1;
            }
            else
            {
                bool read = (flags & EQUIP_ITEM_COUNT_INT) != 0
                    ? Read<int>(ref item.count)
                    : Read<byte, int>(ref item.count);
                if (!read)
                {
                    return false;
                }
            }

            if ((flags & EQUIP_ITEM_FULL_STATUS) != 0)
            {
                item.status = 1.0f;
            }
            else
            {
                byte status = 0;
                if (!Read<byte>(ref status))
                {
                    return false;
                }
                item.status = (float)UnpackFraction(status);
            }

            ushort itemID = 0;
            if (!Read<ushort>(ref itemID))
            {
                return false;
            }
            item.archID = Archetype.SmallIDToLargeID(itemID);

            bool idRead = (flags & EQUIP_ITEM_ID_SHORT) != 0
                ? Read<ushort>(ref item.id)
                : Read<byte, ushort>(ref item.id);
            if (!idRead)
            {
                return false;
            }

            if ((flags & EQUIP_ITEM_INTERNAL) == 0)
            {
                if ((flags & EQUIP_ITEM_HARDPOINT_NAME) != 0)
                {
                    byte length = 0;
                    if (!Read<byte>(ref length))
                    {
                        return false;
                    }
                    item.hardpointLength = length;
                    if (length > 0 && !ReadArray(ref item.hardpoint, length))
                    {
                        return false;
                    }
                }
                else
                {
                    byte hardpointID = 0;
                    if (!Read<byte>(ref hardpointID))
                    {
                        return false;
                    }
                    string? name = GetHardpointName(hardpointID);
                    if (name != null)
                    {
                        byte[] text = CRuntime.Ansi(name);
                        item.hardpointLength = (ushort)(text.Length + 1);
                        item.hardpoint = new byte[item.hardpointLength];
                        text.CopyTo(item.hardpoint, 0);
                    }
                }
            }
            equipment.Add(item);
        }

        byte groupCount = 0;
        if (!Read<byte>(ref groupCount))
        {
            return false;
        }
        for (uint i = 0; i < groupCount; i++)
        {
            byte groupID = 0;
            byte groupHealth = 0;
            if (!Read<byte>(ref groupID) ||
                !Read<byte>(ref groupHealth))
            {
                return false;
            }
            CollisionGroupDesc group = default;
            group.id = groupID;
            group.health = (float)UnpackFraction(groupHealth);
            groups.push_back(group);
        }

        if (SinglePlayer())
        {
            uint entries = 0;
            if (!Read<uint>(ref entries))
            {
                return false;
            }
            for (uint i = 0; i < entries; i++)
            {
                DamageEntry entry = new DamageEntry();
                int fate = 0;
                if (!Read<ushort>(ref entry.subObj) ||
                    !Read<int>(ref fate) ||
                    !Read<float>(ref entry.health))
                {
                    return false;
                }
                entry.fate = (DamageEntry.SubObjFate)fate;
                damage.damageEntries.push_back(entry);
            }
        }
        return true;
    }
}

internal static partial class CreateObjectPacket_cpp
{
    public const int EQUIP_ITEM_EQUIPPED = 0x01;
    public const int EQUIP_ITEM_UNKNOWN0F = 0x02;
    public const int EQUIP_ITEM_COUNT_INT = 0x04;
    public const int EQUIP_ITEM_ID_SHORT = 0x08;
    public const int EQUIP_ITEM_HARDPOINT_NAME = 0x10;
    public const int EQUIP_ITEM_INTERNAL = 0x20;
    public const int EQUIP_ITEM_FULL_STATUS = 0x40;
    public const int EQUIP_ITEM_ONE = 0x80;

    internal static byte PackFraction(double value)
    {
        return (byte)PacketTruncate(value * 255.0);
    }

    internal static double UnpackFraction(byte value)
    {
        return value * (1.0 / 255.0);
    }
}
