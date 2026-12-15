namespace Liberty.Game.Network;

public class ServerSendCommPacket : Packet
{
    public ObjectId Sender = ObjectId.None;
    public ObjectId Receiver = ObjectId.None;
    public uint Voice = 0;
    public Costume Costume = new();
    public StringId Name = StringId.None;
    private const float MaximumRadioSilence = 10.0f;

    public uint[] Lines = [];
    public sbyte LineCount = 0;
    public StringId Kind = StringId.None;
    public float RadioSilence = 0.0f;
    public bool HasCostume = true;

    public ServerSendCommPacket()
    {
        SetType(PacketType.SendComm);
    }

    public void SetLines(global::System.ReadOnlySpan<uint> ids, int count)
    {
        Lines = new uint[count];
        LineCount = (sbyte)count;
        for (int lineIndex = 0; lineIndex < count; lineIndex++)
        {
            Lines[lineIndex] = ids[lineIndex];
        }
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Sender) ||
            !WriteId(Receiver) ||
            !WriteUInt32(Voice) ||
            !WriteBool(HasCostume))
        {
            return PacketResult.WriteFailed;
        }

        if (HasCostume)
        {
            if (!WriteUInt32(Costume.Head) ||
                !WriteUInt32(Costume.Body) ||
                !WriteByte((byte)Costume.AccessoryCount))
            {
                return PacketResult.WriteFailed;
            }
            for (int accessoryIndex = 0; accessoryIndex < Costume.AccessoryCount; accessoryIndex++)
            {
                if (!WriteUInt32(Costume.Accessories[accessoryIndex]))
                {
                    return PacketResult.WriteFailed;
                }
            }
        }

        if (!WriteUInt32((uint)Name) ||
            !WriteSByte(LineCount))
        {
            return PacketResult.WriteFailed;
        }
        for (int lineIndex = 0; lineIndex < LineCount; lineIndex++)
        {
            if (!WriteUInt32(Lines[lineIndex]))
            {
                return PacketResult.WriteFailed;
            }
        }

        byte packedRadioSilence = (byte)Truncate((double)RadioSilence * (double)(1.0f / MaximumRadioSilence) * 255.0);
        if (!WriteUInt16((ushort)Kind) ||
            !WriteByte(packedRadioSilence))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Sender) ||
            !ReadId(ref Receiver) ||
            !ReadUInt32(ref Voice) ||
            !ReadBool(ref HasCostume))
        {
            return Cursor.Error;
        }

        Costume.LeftHand = 0;
        Costume.RightHand = 0;
        if (HasCostume)
        {
            byte accessoryCount = 0;
            if (!ReadUInt32(ref Costume.Head) ||
                !ReadUInt32(ref Costume.Body) ||
                !ReadByte(ref accessoryCount))
            {
                return Cursor.Error;
            }
            if (accessoryCount > Costume.MaxAccessories)
            {
                return PacketResult.TooLong;
            }
            uint[] accessoryIds = new uint[accessoryCount];
            for (int accessoryIndex = 0; accessoryIndex < accessoryIds.Length; accessoryIndex++)
            {
                if (!ReadUInt32(ref accessoryIds[accessoryIndex]))
                {
                    Costume.SetAccessories(accessoryIds);
                    return Cursor.Error;
                }
            }
            Costume.SetAccessories(accessoryIds);
        }
        else
        {
            Costume.Head = 0;
            Costume.Body = 0;
            Costume.SetAccessories(default);
        }

        Lines = [];
        ushort packedKind = 0;
        byte packedRadioSilence = 0;
        if (!ReadEnum(ref Name) ||
            !ReadSByte(ref LineCount) ||
            !ReadUInt32Array(ref Lines, (uint)(int)LineCount) ||
            !ReadUInt16(ref packedKind) ||
            !ReadByte(ref packedRadioSilence))
        {
            return Cursor.Error;
        }
        Kind = (StringId)packedKind;
        RadioSilence = (float)(packedRadioSilence * ((double)MaximumRadioSilence / 255.0));
        return EndRead(ref read);
    }
}
