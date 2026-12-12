namespace Liberty.Game.Network;

public class CommonRequestBestPathPacket : Packet
{
    public BestPath Path = new();

    public CommonRequestBestPathPacket()
    {
        SetType(CommonPacketType.RequestBestPath);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint count = (uint)Path.Waypoints.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(HeaderSize + count * WaypointSize) ||
            !WriteUInt32(Path.Id) ||
            !WriteInt32((int)count) ||
            !WriteBool(Path.Failed))
        {
            return PacketResult.WriteFailed;
        }
        foreach (BestPathWaypoint waypoint in Path.Waypoints)
        {
            if (!WriteSingle(waypoint.Position.X) ||
                !WriteSingle(waypoint.Position.Y) ||
                !WriteSingle(waypoint.Position.Z) ||
                !WriteUInt32(waypoint.Object) ||
                !WriteUInt32(waypoint.System))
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
            !ReadUInt32(ref Path.Id) ||
            !ReadInt32(ref count) ||
            !ReadBool(ref Path.Failed))
        {
            return Cursor.Error;
        }
        if (count < 0 || size != HeaderSize + (ulong)count * WaypointSize)
        {
            return PacketResult.InvalidArgument;
        }
        if (!CanRead((ulong)count * WaypointSize))
        {
            return Cursor.Error;
        }

        global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(Path.Waypoints, (int)count);
        foreach (ref BestPathWaypoint waypoint in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Path.Waypoints))
        {
            if (!ReadSingle(ref waypoint.Position.X) ||
                !ReadSingle(ref waypoint.Position.Y) ||
                !ReadSingle(ref waypoint.Position.Z) ||
                !ReadUInt32(ref waypoint.Object) ||
                !ReadUInt32(ref waypoint.System))
            {
                return Cursor.Error;
            }
        }
        return EndRead(ref read);
    }

    internal const uint HeaderSize = 4 + 4 + 1;
    internal const uint WaypointSize = 5 * 4;
}
