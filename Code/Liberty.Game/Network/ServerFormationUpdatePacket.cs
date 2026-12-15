namespace Liberty.Game.Network;

public class ServerFormationUpdatePacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public PacketVector Offset;

    public ServerFormationUpdatePacket()
    {
        SetType(PacketType.FormationUpdate);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteVector(Offset))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Ship) ||
            !ReadVector(ref Offset))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
