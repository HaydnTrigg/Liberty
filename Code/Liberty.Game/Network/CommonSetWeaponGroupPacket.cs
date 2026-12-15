namespace Liberty.Game.Network;

public class CommonSetWeaponGroupPacket : Packet
{
    public string Groups = "";

    public CommonSetWeaponGroupPacket()
    {
        SetType(PacketType.SetWeaponGroup);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint size = (uint)Groups.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(size) ||
            !WriteBytes(AnsiBytes(Groups), size))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return Cursor.Error;
        }
        byte[] bytes = new byte[size];
        bool readSucceeded = ReadBytes(bytes, size);
        Groups = global::System.Text.Encoding.Latin1.GetString(bytes);
        if (!readSucceeded)
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
