namespace Liberty.Game.Network;

public class CommonSetMissionLogPacket : Packet
{
    public MissionLogData Log = new();

    public CommonSetMissionLogPacket()
    {
        SetType(PacketType.SetMissionLog);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint size = HeaderSize;
        foreach (FormattedText entry in Log.Entries)
        {
            size += entry.GetFlattenedSize();
        }
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(size) ||
            !WriteInt32((int)Log.Change) ||
            !WriteInt32(Log.Entries.Count))
        {
            return PacketResult.WriteFailed;
        }
        foreach (FormattedText entry in Log.Entries)
        {
            if (!WriteFormattedText(entry))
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
        int change = 0;
        int count = 0;
        if (!ReadUInt32(ref size))
        {
            return Cursor.Error;
        }
        if (size < HeaderSize)
        {
            return PacketResult.InvalidArgument;
        }
        if (!CanRead(size) ||
            !ReadInt32(ref change) ||
            !ReadInt32(ref count))
        {
            return Cursor.Error;
        }
        Log.Change = (MissionLogChange)change;
        if (count < 0 || (uint)count > (size - HeaderSize) / MinimumEntrySize)
        {
            return PacketResult.InvalidArgument;
        }

        uint entriesEnd = Cursor.Size + size - HeaderSize;
        if (Log.Entries.Count > count)
        {
            Log.Entries.RemoveRange(count, Log.Entries.Count - count);
        }
        while (Log.Entries.Count < count)
        {
            Log.Entries.Add(new FormattedText());
        }
        foreach (FormattedText entry in Log.Entries)
        {
            if (!ReadFormattedText(entry))
            {
                return Cursor.Error;
            }
        }
        if (Cursor.Size != entriesEnd)
        {
            return PacketResult.InvalidArgument;
        }
        return EndRead(ref read);
    }

    internal const uint HeaderSize = 2 * 4;
    internal const uint MinimumEntrySize = 6;
}
