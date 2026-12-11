using System.Collections.Generic;
using static Liberty.Game.Network.CreateObjectPacket_cpp;

namespace Liberty.Game.Network;

public partial class CDAPCreateObjectPacket
{
    protected bool SerializeObject()
    {
        float hits = (float)hitPoints;
        int maxHits = Archetype.GetArchMaxHitPts(archID);
        byte health = (byte)(maxHits != 0 ? PackFraction((double)hits / maxHits) : 0);

        byte accessories = (byte)costume.accessories;
        if (!WriteUInt32(id) ||
            !WriteUInt16(Archetype.LargeIDToSmallID(archID)) ||
            !WriteUInt32(@base) ||
            !WriteInt32(rep) ||
            !WriteUInt32(costume.body) ||
            !WriteUInt32(costume.head) ||
            !WriteByte(accessories) ||
            !WriteUInt32s(costume.accessory, costume.accessories) ||
            !WriteUInt32(voiceID) ||
            !WriteVector(pos) ||
            !WriteSByte(PackUnit(dir.x)) ||
            !WriteSByte(PackUnit(dir.y)) ||
            !WriteSByte(PackUnit(dir.z)) ||
            !WriteSByte(PackUnit(dir.w)) ||
            !WriteByte(health))
        {
            return false;
        }

        List<PacketEquipItem?> items = equipment.GetItems();
        if (!WriteUInt16((ushort)items.Count))
        {
            return false;
        }
        foreach (PacketEquipItem? item in items)
        {
            EquipItemFlags flags = 0;
            byte hardpointID = 0;
            if (item!.equipped)
            {
                flags |= EquipItemFlags.Equipped;
            }
            if (item.count > 255)
            {
                flags |= EquipItemFlags.CountInt;
            }
            if (item.id > 255)
            {
                flags |= EquipItemFlags.IdShort;
            }
            if (item.hardpoint == null)
            {
                flags |= EquipItemFlags.Internal;
            }
            else
            {
                hardpointID = (byte)GetHardpointID(item.hardpoint);
                if (hardpointID == 0)
                {
                    flags |= EquipItemFlags.HardpointName;
                }
            }
            if (item.count == 1)
            {
                flags |= EquipItemFlags.One;
            }
            if (item.status == 1.0f)
            {
                flags |= EquipItemFlags.FullStatus;
            }

            if (!WriteByte((byte)flags))
            {
                return false;
            }

            if (!flags.HasFlag(EquipItemFlags.One))
            {
                bool written = flags.HasFlag(EquipItemFlags.CountInt)
                    ? WriteInt32(item.count)
                    : WriteByte((byte)item.count);
                if (!written)
                {
                    return false;
                }
            }

            if (!flags.HasFlag(EquipItemFlags.FullStatus) && !WriteByte(PackFraction(item.status)))
            {
                return false;
            }

            if (!WriteUInt16(Archetype.LargeIDToSmallID(item.archID)))
            {
                return false;
            }

            bool idWritten = flags.HasFlag(EquipItemFlags.IdShort)
                ? WriteUInt16(item.id)
                : WriteByte((byte)item.id);
            if (!idWritten)
            {
                return false;
            }

            if (!flags.HasFlag(EquipItemFlags.Internal))
            {
                byte[] hardpoint = TerminatedAnsi(item.hardpoint);
                bool hardpointWritten = flags.HasFlag(EquipItemFlags.HardpointName)
                    ? WriteByte((byte)hardpoint.Length) && WriteBytes(hardpoint, (uint)hardpoint.Length)
                    : WriteByte(hardpointID);
                if (!hardpointWritten)
                {
                    return false;
                }
            }
        }

        if (!WriteByte((byte)groups.Count))
        {
            return false;
        }
        foreach (CollisionGroupDesc group in groups)
        {
            if (!WriteByte((byte)group.id) ||
                !WriteByte(PackFraction(group.health)))
            {
                return false;
            }
        }
        return true;
    }

    protected bool UnSerializeObject()
    {
        ushort smallID = 0;
        byte accessories = 0;
        if (!ReadUInt32(ref id) ||
            !ReadUInt16(ref smallID))
        {
            return false;
        }
        archID = Archetype.SmallIDToLargeID(smallID);

        costume.leftHand = 0;
        costume.rightHand = 0;
        if (!ReadUInt32(ref @base) ||
            !ReadInt32(ref rep) ||
            !ReadUInt32(ref costume.body) ||
            !ReadUInt32(ref costume.head) ||
            !ReadByte(ref accessories))
        {
            return false;
        }
        costume.accessories = accessories;
        if (accessories > 0)
        {
            if (!ReadUInt32Array(ref costume.accessory, accessories))
            {
                return false;
            }
        }

        sbyte x = 0, y = 0, z = 0, w = 0;
        byte health = 0;
        if (!ReadUInt32(ref voiceID) ||
            !ReadVector(ref pos) ||
            !ReadSByte(ref x) ||
            !ReadSByte(ref y) ||
            !ReadSByte(ref z) ||
            !ReadSByte(ref w) ||
            !ReadByte(ref health))
        {
            return false;
        }
        dir.x = UnpackUnit(x);
        dir.y = UnpackUnit(y);
        dir.z = UnpackUnit(z);
        dir.w = UnpackUnit(w);
        hitPoints = (int)PacketTruncate(Archetype.GetArchMaxHitPts(archID) * UnpackFraction(health));

        ushort count = 0;
        if (!ReadUInt16(ref count))
        {
            return false;
        }
        for (ushort i = 0; i < count; i++)
        {
            PacketEquipItem item = new PacketEquipItem();

            byte bits = 0;
            if (!ReadByte(ref bits))
            {
                return false;
            }
            EquipItemFlags flags = (EquipItemFlags)bits;
            item.equipped = flags.HasFlag(EquipItemFlags.Equipped);

            if (flags.HasFlag(EquipItemFlags.One))
            {
                item.count = 1;
            }
            else
            {
                bool read = flags.HasFlag(EquipItemFlags.CountInt)
                    ? ReadInt32(ref item.count)
                    : ReadByte(ref item.count);
                if (!read)
                {
                    return false;
                }
            }

            if (flags.HasFlag(EquipItemFlags.FullStatus))
            {
                item.status = 1.0f;
            }
            else
            {
                byte status = 0;
                if (!ReadByte(ref status))
                {
                    return false;
                }
                item.status = (float)UnpackFraction(status);
            }

            ushort itemID = 0;
            if (!ReadUInt16(ref itemID))
            {
                return false;
            }
            item.archID = Archetype.SmallIDToLargeID(itemID);

            bool idRead = flags.HasFlag(EquipItemFlags.IdShort)
                ? ReadUInt16(ref item.id)
                : ReadByte(ref item.id);
            if (!idRead)
            {
                return false;
            }

            if (!flags.HasFlag(EquipItemFlags.Internal))
            {
                if (flags.HasFlag(EquipItemFlags.HardpointName))
                {
                    byte length = 0;
                    if (!ReadByte(ref length))
                    {
                        return false;
                    }
                    if (!ReadTerminatedAnsi(ref item.hardpoint, length))
                    {
                        return false;
                    }
                }
                else
                {
                    byte hardpointID = 0;
                    if (!ReadByte(ref hardpointID))
                    {
                        return false;
                    }
                    string? name = GetHardpointName(hardpointID);
                    if (name != null)
                    {
                        SetHardpoint(item, name);
                    }
                }
            }
            equipment.Add(item);
        }

        byte groupCount = 0;
        if (!ReadByte(ref groupCount))
        {
            return false;
        }
        for (uint i = 0; i < groupCount; i++)
        {
            byte groupID = 0;
            byte groupHealth = 0;
            if (!ReadByte(ref groupID) ||
                !ReadByte(ref groupHealth))
            {
                return false;
            }
            CollisionGroupDesc group = default;
            group.id = groupID;
            group.health = (float)UnpackFraction(groupHealth);
            groups.Add(group);
        }
        return true;
    }
}

internal static partial class CreateObjectPacket_cpp
{
    internal static byte PackFraction(double value)
    {
        return (byte)PacketTruncate(value * 255.0);
    }

    internal static double UnpackFraction(byte value)
    {
        return value * (1.0 / 255.0);
    }
}

[global::System.Flags]
internal enum EquipItemFlags : byte
{
    Equipped = 0x01,
    CountInt = 0x04,
    IdShort = 0x08,
    HardpointName = 0x10,
    Internal = 0x20,
    FullStatus = 0x40,
    One = 0x80,
}
