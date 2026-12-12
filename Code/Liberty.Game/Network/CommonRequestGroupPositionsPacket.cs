using System.Collections.Generic;

namespace Liberty.Game.Network;

public class CommonRequestGroupPositionsPacket : Packet
{
    public List<GroupPosition> Positions = new();

    public CommonRequestGroupPositionsPacket()
    {
        SetType(CommonPacketType.RequestGroupPositions);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint count = (uint)Positions.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(sizeof(int) + count * PositionSize) ||
            !WriteInt32((int)count))
        {
            return PacketResult.WriteFailed;
        }
        foreach (GroupPosition position in Positions)
        {
            if (!WriteSingle(position.Position.X) ||
                !WriteSingle(position.Position.Y) ||
                !WriteSingle(position.Position.Z) ||
                !WriteUInt32(position.Base) ||
                !WriteUInt32(position.System) ||
                !WriteInt32(position.Reputation))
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
        int count = 0;
        if (!ReadUInt32(ref size) ||
            !ReadInt32(ref count))
        {
            return Cursor.Error;
        }
        if (count < 0 || size != sizeof(int) + (ulong)count * PositionSize)
        {
            return PacketResult.InvalidArgument;
        }
        if (!CanRead((ulong)count * PositionSize))
        {
            return Cursor.Error;
        }

        for (int positionIndex = 0; positionIndex < count; positionIndex++)
        {
            GroupPosition position = default;
            if (!ReadSingle(ref position.Position.X) ||
                !ReadSingle(ref position.Position.Y) ||
                !ReadSingle(ref position.Position.Z) ||
                !ReadUInt32(ref position.Base) ||
                !ReadUInt32(ref position.System) ||
                !ReadInt32(ref position.Reputation))
            {
                return Cursor.Error;
            }
            Positions.Add(position);
        }
        return EndRead(ref read);
    }

    internal const uint PositionSize = 6 * 4;
}
