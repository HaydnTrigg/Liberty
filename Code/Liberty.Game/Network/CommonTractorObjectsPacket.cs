using System.Collections.Generic;

namespace Liberty.Game.Network;

public class CommonTractorObjectsPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public ushort Tractor = 0;
    public List<ObjectId> Objects = new();

    public CommonTractorObjectsPacket()
    {
        SetType(PacketType.TractorObjects);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteUInt16(Tractor) ||
            !WriteUInt16((ushort)Objects.Count))
        {
            return PacketResult.WriteFailed;
        }
        foreach (ObjectId @object in Objects)
        {
            if (!WriteId(@object))
            {
                return PacketResult.WriteFailed;
            }
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort count = 0;
        if (!ReadId(ref Ship) ||
            !ReadUInt16(ref Tractor) ||
            !ReadUInt16(ref count))
        {
            return Cursor.Error;
        }
        for (ushort objectIndex = 0; objectIndex < count; objectIndex++)
        {
            ObjectId @object = ObjectId.None;
            if (!ReadId(ref @object))
            {
                return Cursor.Error;
            }
            Objects.Add(@object);
        }
        return EndRead(ref read);
    }
}
