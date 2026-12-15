namespace Liberty.Game.Network;

public class InfoRequestPacket : Packet
{
    public uint Id = 0;
    public bool Enter = false;

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Id) ||
            !WriteBool(Enter))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Id) ||
            !ReadBool(ref Enter))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
