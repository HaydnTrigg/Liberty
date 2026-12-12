namespace Liberty.Game.Network;

public class CommonRequestPlayerStatsPacket : Packet
{
    public bool IsAnswer = false;
    public PlayerStats Stats = new();

    public CommonRequestPlayerStatsPacket()
    {
        SetType(CommonPacketType.RequestPlayerStats);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PacketResult.WriteFailed;
        }
        if (!IsAnswer)
        {
            if (!WriteUInt32(0))
            {
                return PacketResult.WriteFailed;
            }
            return EndWrite(ref written);
        }

        uint killCount = (uint)Stats.Kills.Count;
        uint feelingCount = (uint)Stats.Feelings.Count;
        if (!WriteUInt32(HeaderSize + (killCount + feelingCount) * EntrySize) ||
            !WriteInt32(Stats.MissionsCompleted) ||
            !WriteSingle(Stats.TimePlayed) ||
            !WriteInt32(Stats.SystemsVisited) ||
            !WriteInt32(Stats.BasesVisited) ||
            !WriteInt32(Stats.HolesVisited) ||
            !WriteInt32((int)killCount) ||
            !WriteInt32(Stats.Rank) ||
            !WriteInt32(Stats.Worth) ||
            !WriteInt32(Stats.MoneyToNextRank) ||
            !WriteInt32((int)feelingCount))
        {
            return PacketResult.WriteFailed;
        }
        foreach (ShipTypeKills kill in Stats.Kills)
        {
            if (!WriteUInt32(kill.ShipArchetype) ||
                !WriteInt32(kill.Count))
            {
                return PacketResult.WriteFailed;
            }
        }
        foreach (ReputationRelation feeling in Stats.Feelings)
        {
            if (!WriteUInt32(feeling.Group) ||
                !WriteSingle(feeling.Feeling))
            {
                return PacketResult.WriteFailed;
            }
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size))
        {
            return Cursor.Error;
        }
        IsAnswer = size != 0;
        if (!IsAnswer)
        {
            return EndRead(ref read);
        }

        int killCount = 0;
        int feelingCount = 0;
        if (!ReadInt32(ref Stats.MissionsCompleted) ||
            !ReadSingle(ref Stats.TimePlayed) ||
            !ReadInt32(ref Stats.SystemsVisited) ||
            !ReadInt32(ref Stats.BasesVisited) ||
            !ReadInt32(ref Stats.HolesVisited) ||
            !ReadInt32(ref killCount) ||
            !ReadInt32(ref Stats.Rank) ||
            !ReadInt32(ref Stats.Worth) ||
            !ReadInt32(ref Stats.MoneyToNextRank) ||
            !ReadInt32(ref feelingCount))
        {
            return Cursor.Error;
        }
        if (killCount < 0 || feelingCount < 0 ||
            size != HeaderSize + ((ulong)killCount + (ulong)feelingCount) * EntrySize)
        {
            return PacketResult.InvalidArgument;
        }
        if (!CanRead(size - HeaderSize))
        {
            return Cursor.Error;
        }

        global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(Stats.Kills, (int)killCount);
        foreach (ref ShipTypeKills kill in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Stats.Kills))
        {
            if (!ReadUInt32(ref kill.ShipArchetype) ||
                !ReadInt32(ref kill.Count))
            {
                return Cursor.Error;
            }
        }
        global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(Stats.Feelings, (int)feelingCount);
        foreach (ref ReputationRelation feeling in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Stats.Feelings))
        {
            if (!ReadUInt32(ref feeling.Group) ||
                !ReadSingle(ref feeling.Feeling))
            {
                return Cursor.Error;
            }
        }
        return EndRead(ref read);
    }

    internal const uint HeaderSize = 10 * 4;
    internal const uint EntrySize = 2 * 4;
}
