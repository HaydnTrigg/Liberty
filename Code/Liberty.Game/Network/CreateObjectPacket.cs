using System.Collections.Generic;

namespace Liberty.Game.Network;

public class CreateObjectPacket : Packet
{
    public ObjectId Id = ObjectId.None;
    public ArchetypeId ArchetypeId = ArchetypeId.None;
    public BaseId Base = BaseId.None;
    public int Reputation = 0;
    public PacketCostume Costume = new();
    public uint VoiceId = 0;
    public PacketVector Position;
    public PacketQuaternion Orientation = new();
    public int HitPoints = 0;
    public uint Loadout = 0;
    public PacketEquipList Equipment = new();
    public List<CollisionGroupState> Groups = new();

    protected bool SerializeObject()
    {
        float hitPoints = (float)HitPoints;
        int maxHitPoints = Archetype.GetMaxHitPoints(ArchetypeId);
        byte health = (byte)(maxHitPoints != 0 ? PackFraction((double)hitPoints / maxHitPoints) : 0);

        byte accessories = (byte)Costume.AccessoryCount;
        if (!WriteId(Id) ||
            !WriteUInt16(Archetype.LargeIdToSmallId(ArchetypeId)) ||
            !WriteId(Base) ||
            !WriteInt32(Reputation) ||
            !WriteUInt32(Costume.Body) ||
            !WriteUInt32(Costume.Head) ||
            !WriteByte(accessories) ||
            !WriteUInt32s(Costume.Accessories, Costume.AccessoryCount) ||
            !WriteUInt32(VoiceId) ||
            !WriteVector(Position) ||
            !WriteSByte(PackUnit(Orientation.X)) ||
            !WriteSByte(PackUnit(Orientation.Y)) ||
            !WriteSByte(PackUnit(Orientation.Z)) ||
            !WriteSByte(PackUnit(Orientation.W)) ||
            !WriteByte(health))
        {
            return false;
        }

        List<PacketEquipItem> items = Equipment.GetItems();
        if (!WriteUInt16((ushort)items.Count))
        {
            return false;
        }
        foreach (PacketEquipItem item in items)
        {
            EquipItemFlags flags = 0;
            byte hardpointId = 0;
            if (item.Equipped)
            {
                flags |= EquipItemFlags.Equipped;
            }
            if (item.Count > byte.MaxValue)
            {
                flags |= EquipItemFlags.CountInt;
            }
            if (item.SubObjectId > byte.MaxValue)
            {
                flags |= EquipItemFlags.IdShort;
            }
            if (item.Hardpoint == null)
            {
                flags |= EquipItemFlags.Internal;
            }
            else
            {
                hardpointId = (byte)HardpointNames.IdOf(item.Hardpoint);
                if (hardpointId == 0)
                {
                    flags |= EquipItemFlags.HardpointName;
                }
            }
            if (item.Count == 1)
            {
                flags |= EquipItemFlags.One;
            }
            if (item.Status == 1.0f)
            {
                flags |= EquipItemFlags.FullStatus;
            }

            if (!WriteByte((byte)flags))
            {
                return false;
            }

            if (!flags.HasFlag(EquipItemFlags.One))
            {
                bool countWritten = flags.HasFlag(EquipItemFlags.CountInt)
                    ? WriteInt32(item.Count)
                    : WriteByte((byte)item.Count);
                if (!countWritten)
                {
                    return false;
                }
            }

            if (!flags.HasFlag(EquipItemFlags.FullStatus) && !WriteByte(PackFraction(item.Status)))
            {
                return false;
            }

            if (!WriteUInt16(Archetype.LargeIdToSmallId(item.ArchetypeId)))
            {
                return false;
            }

            bool idWritten = flags.HasFlag(EquipItemFlags.IdShort)
                ? WriteUInt16(item.SubObjectId)
                : WriteByte((byte)item.SubObjectId);
            if (!idWritten)
            {
                return false;
            }

            if (!flags.HasFlag(EquipItemFlags.Internal))
            {
                byte[] hardpoint = TerminatedAnsi(item.Hardpoint);
                bool hardpointWritten = flags.HasFlag(EquipItemFlags.HardpointName)
                    ? WriteByte((byte)hardpoint.Length) && WriteBytes(hardpoint, (uint)hardpoint.Length)
                    : WriteByte(hardpointId);
                if (!hardpointWritten)
                {
                    return false;
                }
            }
        }

        if (!WriteByte((byte)Groups.Count))
        {
            return false;
        }
        foreach (CollisionGroupState group in Groups)
        {
            if (!WriteByte((byte)group.Id) ||
                !WriteByte(PackFraction(group.Health)))
            {
                return false;
            }
        }
        return true;
    }

    protected bool DeserializeObject()
    {
        ushort smallArchetypeId = 0;
        byte accessories = 0;
        if (!ReadId(ref Id) ||
            !ReadUInt16(ref smallArchetypeId))
        {
            return false;
        }
        ArchetypeId = Archetype.SmallIdToLargeId(smallArchetypeId);

        Costume.LeftHand = 0;
        Costume.RightHand = 0;
        if (!ReadId(ref Base) ||
            !ReadInt32(ref Reputation) ||
            !ReadUInt32(ref Costume.Body) ||
            !ReadUInt32(ref Costume.Head) ||
            !ReadByte(ref accessories))
        {
            return false;
        }
        Costume.AccessoryCount = accessories;
        if (accessories > 0)
        {
            if (!ReadUInt32Array(ref Costume.Accessories, accessories))
            {
                return false;
            }
        }

        sbyte x = 0, y = 0, z = 0, w = 0;
        byte health = 0;
        if (!ReadUInt32(ref VoiceId) ||
            !ReadVector(ref Position) ||
            !ReadSByte(ref x) ||
            !ReadSByte(ref y) ||
            !ReadSByte(ref z) ||
            !ReadSByte(ref w) ||
            !ReadByte(ref health))
        {
            return false;
        }
        Orientation.X = UnpackUnit(x);
        Orientation.Y = UnpackUnit(y);
        Orientation.Z = UnpackUnit(z);
        Orientation.W = UnpackUnit(w);
        HitPoints = (int)Truncate(Archetype.GetMaxHitPoints(ArchetypeId) * UnpackFraction(health));

        ushort count = 0;
        if (!ReadUInt16(ref count))
        {
            return false;
        }
        for (ushort itemIndex = 0; itemIndex < count; itemIndex++)
        {
            PacketEquipItem item = new PacketEquipItem();

            byte flagByte = 0;
            if (!ReadByte(ref flagByte))
            {
                return false;
            }
            EquipItemFlags flags = (EquipItemFlags)flagByte;
            item.Equipped = flags.HasFlag(EquipItemFlags.Equipped);

            if (flags.HasFlag(EquipItemFlags.One))
            {
                item.Count = 1;
            }
            else
            {
                bool countRead = flags.HasFlag(EquipItemFlags.CountInt)
                    ? ReadInt32(ref item.Count)
                    : ReadByte(ref item.Count);
                if (!countRead)
                {
                    return false;
                }
            }

            if (flags.HasFlag(EquipItemFlags.FullStatus))
            {
                item.Status = 1.0f;
            }
            else
            {
                byte status = 0;
                if (!ReadByte(ref status))
                {
                    return false;
                }
                item.Status = (float)UnpackFraction(status);
            }

            ushort smallItemArchetypeId = 0;
            if (!ReadUInt16(ref smallItemArchetypeId))
            {
                return false;
            }
            item.ArchetypeId = Archetype.SmallIdToLargeId(smallItemArchetypeId);

            bool idRead = flags.HasFlag(EquipItemFlags.IdShort)
                ? ReadUInt16(ref item.SubObjectId)
                : ReadByte(ref item.SubObjectId);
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
                    if (!ReadTerminatedAnsi(ref item.Hardpoint, length))
                    {
                        return false;
                    }
                }
                else
                {
                    byte hardpointId = 0;
                    if (!ReadByte(ref hardpointId))
                    {
                        return false;
                    }
                    string? name = HardpointNames.NameOf(hardpointId);
                    if (name != null)
                    {
                        PacketEquipItem.SetHardpoint(item, name);
                    }
                }
            }
            Equipment.Add(item);
        }

        byte groupCount = 0;
        if (!ReadByte(ref groupCount))
        {
            return false;
        }
        for (uint groupIndex = 0; groupIndex < groupCount; groupIndex++)
        {
            byte groupId = 0;
            byte groupHealth = 0;
            if (!ReadByte(ref groupId) ||
                !ReadByte(ref groupHealth))
            {
                return false;
            }
            CollisionGroupState group = default;
            group.Id = groupId;
            group.Health = (float)UnpackFraction(groupHealth);
            Groups.Add(group);
        }
        return true;
    }

    internal static byte PackFraction(double value)
    {
        return (byte)Truncate(value * 255.0);
    }

    internal static double UnpackFraction(byte value)
    {
        return value * (1.0 / 255.0);
    }
}
