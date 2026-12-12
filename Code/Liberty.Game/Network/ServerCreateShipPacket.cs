namespace Liberty.Game.Network;

public class ServerCreateShipPacket : CreateObjectPacket
{
    public bool UsingTradelane = false;
    public PacketVector Velocity;
    public uint OwnerPlayer = 0;
    public byte Rank = 0;
    public ushort GroupId = 0;
    public FormattedText FirstName = new();
    public FormattedText SecondName = new();
    public string? Name;
    public uint Affiliation = 0;
    public float Attitude = 0.0f;
    public bool Flagged = false;

    public ServerCreateShipPacket()
    {
        SetType(ServerPacketType.CreateShip);
    }

    public void SetName(string? name)
    {
        if (name != null)
        {
            Name = Text.BeforeNul(name);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        CreateShipFlags flags = 0;
        if (UsingTradelane)
        {
            flags |= CreateShipFlags.UsingTradelane;
        }
        if (OwnerPlayer != 0)
        {
            flags |= CreateShipFlags.Player;
        }
        if (Flagged)
        {
            flags |= CreateShipFlags.Flagged;
        }

        if (!BeginWrite(buffer, maxSize) ||
            !SerializeObject() ||
            !WriteByte((byte)flags) ||
            !WriteVector(Velocity) ||
            !WriteByte(Rank))
        {
            return PacketResult.WriteFailed;
        }

        if (flags.HasFlag(CreateShipFlags.Player))
        {
            string text = Name ?? "";
            if (!WriteByte((byte)OwnerPlayer) ||
                !WriteUInt16(GroupId) ||
                !WriteByte((byte)text.Length) || !WriteChars(text, (uint)text.Length))
            {
                return PacketResult.WriteFailed;
            }
        }
        else if (!WriteFormattedText(FirstName) || !WriteFormattedText(SecondName))
        {
            return PacketResult.WriteFailed;
        }

        if (!WriteUInt32(Affiliation) || !WriteSByte(PackUnit(Attitude)))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte bits = 0;
        if (!DeserializeObject() ||
            !ReadByte(ref bits))
        {
            return Cursor.Error;
        }
        CreateShipFlags flags = (CreateShipFlags)bits;
        if (flags.HasFlag(CreateShipFlags.UsingTradelane))
        {
            UsingTradelane = true;
        }
        if (flags.HasFlag(CreateShipFlags.Flagged))
        {
            Flagged = true;
        }
        if (!ReadVector(ref Velocity) ||
            !ReadByte(ref Rank))
        {
            return Cursor.Error;
        }

        if (flags.HasFlag(CreateShipFlags.Player))
        {
            if (!ReadByte(ref OwnerPlayer) ||
                !ReadUInt16(ref GroupId))
            {
                return Cursor.Error;
            }
            sbyte length = 0;
            if (!ReadSByte(ref length))
            {
                return Cursor.Error;
            }
            string text = "";
            if (!ReadChars(ref text, (uint)(int)length))
            {
                return Cursor.Error;
            }
            Name = Text.BeforeNul(text);
        }
        else if (!ReadFormattedText(FirstName) || !ReadFormattedText(SecondName))
        {
            return Cursor.Error;
        }

        sbyte packedAttitude = 0;
        if (!ReadUInt32(ref Affiliation) ||
            !ReadSByte(ref packedAttitude))
        {
            return Cursor.Error;
        }
        Attitude = UnpackUnit(packedAttitude);
        return EndRead(ref read);
    }
}
