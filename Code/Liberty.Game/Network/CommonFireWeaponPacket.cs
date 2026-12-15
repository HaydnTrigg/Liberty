using System.Collections.Generic;

namespace Liberty.Game.Network;

public class CommonFireWeaponPacket : Packet
{
    public ObjectId Object = ObjectId.None;
    public PacketVector Target;
    public List<ushort> HardpointIds = new();

    private const double ByteRange = 64.0;

    private const double ShortRange = 8192.0;

    public CommonFireWeaponPacket()
    {
        Target = new PacketVector(float.MaxValue, float.MaxValue, float.MaxValue);
        SetType(PacketType.FireWeapon);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Object))
        {
            return PacketResult.WriteFailed;
        }

        FireWeaponFlags flags = 0;
        float absoluteX = (float)global::System.Math.Abs((double)Target.X);
        if (absoluteX < ByteRange)
        {
            flags = FireWeaponFlags.XByte;
        }
        else if (absoluteX < ShortRange)
        {
            flags = FireWeaponFlags.XShort;
        }
        float absoluteY = (float)global::System.Math.Abs((double)Target.Y);
        if (absoluteY < ByteRange)
        {
            flags |= FireWeaponFlags.YByte;
        }
        else if (absoluteY < ShortRange)
        {
            flags |= FireWeaponFlags.YShort;
        }
        if (global::System.Math.Abs((double)Target.Z) < ByteRange)
        {
            flags |= FireWeaponFlags.ZByte;
        }
        if (HardpointIds.Count == 1)
        {
            flags |= FireWeaponFlags.OneHardpoint;
        }

        bool WriteCoordinate(float value, FireWeaponFlags byteFlag, FireWeaponFlags shortFlag)
        {
            if (flags.HasFlag(byteFlag))
            {
                return WriteSByte((sbyte)Truncate(value * (1.0f / (float)ByteRange) * 127.0));
            }
            if (flags.HasFlag(shortFlag))
            {
                return WriteInt16((short)Truncate(value * (1.0f / (float)ShortRange) * 32767.0));
            }
            return WriteSingle(value);
        }

        if (!WriteByte((byte)flags) ||
            !WriteCoordinate(Target.X, FireWeaponFlags.XByte, FireWeaponFlags.XShort) ||
            !WriteCoordinate(Target.Y, FireWeaponFlags.YByte, FireWeaponFlags.YShort) ||
            !WriteCoordinate(Target.Z, FireWeaponFlags.ZByte, FireWeaponFlags.ZShort))
        {
            return PacketResult.WriteFailed;
        }

        byte hardpointCount = (byte)HardpointIds.Count;
        if (hardpointCount != 1 && !WriteByte(hardpointCount))
        {
            return PacketResult.WriteFailed;
        }

        foreach (ushort hardpointId in HardpointIds)
        {
            if (!WriteUInt16(hardpointId))
            {
                return PacketResult.WriteFailed;
            }
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Object))
        {
            return Cursor.Error;
        }

        byte flagByte = 0;
        if (!ReadByte(ref flagByte))
        {
            return Cursor.Error;
        }
        FireWeaponFlags flags = (FireWeaponFlags)flagByte;

        bool ReadCoordinate(ref float value, FireWeaponFlags byteFlag, FireWeaponFlags shortFlag)
        {
            if (flags.HasFlag(byteFlag))
            {
                sbyte packed = 0;
                if (!ReadSByte(ref packed))
                {
                    return false;
                }
                value = (float)(packed * (ByteRange / 127.0));
                return true;
            }
            if (flags.HasFlag(shortFlag))
            {
                short packed = 0;
                if (!ReadInt16(ref packed))
                {
                    return false;
                }
                value = (float)(packed * (ShortRange / 32767.0));
                return true;
            }
            return ReadSingle(ref value);
        }

        if (!ReadCoordinate(ref Target.X, FireWeaponFlags.XByte, FireWeaponFlags.XShort) ||
            !ReadCoordinate(ref Target.Y, FireWeaponFlags.YByte, FireWeaponFlags.YShort) ||
            !ReadCoordinate(ref Target.Z, FireWeaponFlags.ZByte, FireWeaponFlags.ZShort))
        {
            return Cursor.Error;
        }

        byte hardpointCount = 0;
        if (flags.HasFlag(FireWeaponFlags.OneHardpoint))
        {
            hardpointCount = 1;
        }
        else if (!ReadByte(ref hardpointCount))
        {
            return Cursor.Error;
        }

        for (byte hardpointIndex = 0; hardpointIndex < hardpointCount; hardpointIndex++)
        {
            ushort hardpointId = 0;
            if (!ReadUInt16(ref hardpointId))
            {
                return Cursor.Error;
            }
            HardpointIds.Add(hardpointId);
        }
        return EndRead(ref read);
    }
}
