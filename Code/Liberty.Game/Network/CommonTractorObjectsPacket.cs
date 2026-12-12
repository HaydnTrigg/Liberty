using System.Collections.Generic;

namespace Liberty.Game.Network;

public class CommonTractorObjectsPacket : Packet
{
    public uint Ship = 0;
    public ushort Tractor = 0;
    public List<uint> Objects = new();

    public CommonTractorObjectsPacket()
    {
        SetType(CommonPacketType.TractorObjects);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteUInt16(Tractor) ||
            !WriteUInt16((ushort)Objects.Count))
        {
            return PacketResult.WriteFailed;
        }
        foreach (uint @object in Objects)
        {
            if (!WriteUInt32(@object))
            {
                return PacketResult.WriteFailed;
            }
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort count = 0;
        if (!ReadUInt32(ref Ship) ||
            !ReadUInt16(ref Tractor) ||
            !ReadUInt16(ref count))
        {
            return Cursor.Error;
        }
        for (ushort objectIndex = 0; objectIndex < count; objectIndex++)
        {
            uint @object = 0;
            if (!ReadUInt32(ref @object))
            {
                return Cursor.Error;
            }
            Objects.Add(@object);
        }
        return EndRead(ref read);
    }
}
