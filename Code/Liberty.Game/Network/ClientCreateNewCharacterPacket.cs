namespace Liberty.Game.Network;

public class ClientCreateNewCharacterPacket : Packet
{
    public NewCharacterRequest Data = new();

    public ClientCreateNewCharacterPacket()
    {
        SetType(PacketType.CreateNewCharacter);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteString(Data.Name) ||
            !WriteUInt32(Data.Nickname) ||
            !WriteId(Data.Base) ||
            !WriteUInt32(Data.Package) ||
            !WriteUInt32(Data.Pilot))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        string? name = null;
        if (!ReadString(ref name))
        {
            return Cursor.Error;
        }
        if (name != null)
        {
            Data.Name = FixedField.Text(name, NewCharacterRequest.MaxNameLength);
        }

        if (!ReadUInt32(ref Data.Nickname) ||
            !ReadId(ref Data.Base) ||
            !ReadUInt32(ref Data.Package) ||
            !ReadUInt32(ref Data.Pilot))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
