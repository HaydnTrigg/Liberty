namespace Liberty.Game.Network;

public class ServerBurnFusePacket : Packet
{
    public ObjectId Inflictor = ObjectId.None;
    public ObjectId Object = ObjectId.None;
    public uint Fuse = 0;
    public ushort SubObject = 0;
    public float FuseTime = 0.0f;
    public float Lifetime = -1.0f;
    public bool Lit = false;

    public ServerBurnFusePacket()
    {
        SubObject = SubObjectIds.None;
        SetType(PacketType.BurnFuse);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Inflictor) ||
            !WriteId(Object) ||
            !WriteUInt32(Fuse) ||
            !WriteUInt16(SubObject) ||
            !WriteSingle(FuseTime) ||
            !WriteSingle(Lifetime) ||
            !WriteBool(Lit))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Inflictor) ||
            !ReadId(ref Object) ||
            !ReadUInt32(ref Fuse) ||
            !ReadUInt16(ref SubObject) ||
            !ReadSingle(ref FuseTime) ||
            !ReadSingle(ref Lifetime) ||
            !ReadBool(ref Lit))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
