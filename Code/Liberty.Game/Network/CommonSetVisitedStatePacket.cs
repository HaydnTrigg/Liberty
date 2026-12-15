using System.Collections.Generic;

namespace Liberty.Game.Network;

public class CommonSetVisitedStatePacket : Packet
{
    public List<VisitEntry> Visits = new();

    public CommonSetVisitedStatePacket()
    {
        SetType(PacketType.SetVisitedState);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint count = (uint)Visits.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(sizeof(int) + count * VisitEntrySize) ||
            !WriteInt32((int)count))
        {
            return PacketResult.WriteFailed;
        }
        foreach (VisitEntry visit in Visits)
        {
            if (!WriteUInt32(visit.Id) ||
                !WriteByte((byte)visit.Visit))
            {
                return PacketResult.WriteFailed;
            }
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        int count = 0;
        if (!ReadUInt32(ref size) ||
            !ReadInt32(ref count))
        {
            return Cursor.Error;
        }
        if (count < 0 || size != sizeof(int) + (ulong)count * VisitEntrySize)
        {
            return PacketResult.InvalidArgument;
        }
        if (!CanRead((ulong)count * VisitEntrySize))
        {
            return Cursor.Error;
        }

        for (int visitIndex = 0; visitIndex < count; visitIndex++)
        {
            VisitEntry visit = default;
            byte state = 0;
            if (!ReadUInt32(ref visit.Id) ||
                !ReadByte(ref state))
            {
                return Cursor.Error;
            }
            visit.Visit = (VisitState)state;
            Visits.Add(visit);
        }
        return EndRead(ref read);
    }

    internal const uint VisitEntrySize = 4 + 1;
}
