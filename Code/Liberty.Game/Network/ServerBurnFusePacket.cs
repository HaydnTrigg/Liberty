namespace Liberty.Game.Network;

public class ServerBurnFusePacket : Packet
{
    public uint Inflictor = 0;
    public uint Object = 0;
    public uint Fuse = 0;
    public ushort SubObject = 0;
    public float FuseTime = 0.0f;
    public float Lifetime = -1.0f;
    public bool Lit = false;

    public ServerBurnFusePacket()
    {
        SubObject = SubObjectIds.None;
        SetType(ServerPacketType.BurnFuse);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Inflictor) ||
            !WriteUInt32(Object) ||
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

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Inflictor) ||
            !ReadUInt32(ref Object) ||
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
