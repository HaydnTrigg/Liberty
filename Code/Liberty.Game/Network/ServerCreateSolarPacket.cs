namespace Liberty.Game.Network;

public class ServerCreateSolarPacket : CreateObjectPacket
{
    public bool Flagged = false;
    public FormattedText FirstName = new();
    public FormattedText SecondName = new();
    public ReputationGroupId Affiliation;
    public float Attitude = 0.0f;

    public ServerCreateSolarPacket()
    {
        SetType(PacketType.CreateSolar);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !SerializeObject() ||
            !WriteBool(Flagged))
        {
            return PacketResult.WriteFailed;
        }
        if (!WriteId(Affiliation) ||
            !WriteSByte(PackUnit(Attitude)) ||
            !WriteFormattedText(FirstName) ||
            !WriteFormattedText(SecondName))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!DeserializeObject() ||
            !ReadBool(ref Flagged))
        {
            return Cursor.Error;
        }
        sbyte packedAttitude = 0;
        if (!ReadId(ref Affiliation) ||
            !ReadSByte(ref packedAttitude))
        {
            return Cursor.Error;
        }
        Attitude = UnpackUnit(packedAttitude);
        if (!ReadFormattedText(FirstName) ||
            !ReadFormattedText(SecondName))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
