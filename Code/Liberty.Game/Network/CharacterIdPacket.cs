namespace Liberty.Game.Network;

public class CharacterIdPacket : Packet
{
    public CharacterId Id;

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte[] fileName = Id.GetBytes();
        ushort length = (ushort)fileName.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt16(length) ||
            !WriteBytes(fileName, length))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort length = 0;
        if (!ReadUInt16(ref length))
        {
            return Cursor.Error;
        }
        if (length > CharacterId.MaxFileNameLength)
        {
            return PacketResult.TooLong;
        }
        byte[] fileName = new byte[length];
        if (!ReadBytes(fileName, length))
        {
            return Cursor.Error;
        }
        Id = CharacterId.FromBytes(fileName);
        return EndRead(ref read);
    }
}
