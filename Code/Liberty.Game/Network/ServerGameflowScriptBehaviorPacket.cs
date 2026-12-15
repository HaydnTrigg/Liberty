namespace Liberty.Game.Network;

public class ServerGameflowScriptBehaviorPacket : Packet
{
    public ScriptBehavior Behavior = new();

    public ServerGameflowScriptBehaviorPacket()
    {
        SetType(PacketType.GameflowScriptBehavior);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PacketResult.WriteFailed;
        }

        int sizeAt = Cursor.Position;
        if (!WriteUInt32(0) ||
            !WriteUInt32(Behavior.Id) ||
            !WriteId(Behavior.Room) ||
            !WriteBool(Behavior.PlaceEntities) ||
            !WriteBool(Behavior.Autoplay) ||
            !WriteBool(Behavior.Skippable) ||
            !WriteId(Behavior.RelocateLocation) ||
            !WriteId(Behavior.StartRoom) ||
            !WriteBool(Behavior.BindCharacter) ||
            !WriteInt32(Behavior.CharacterCount))
        {
            return PacketResult.WriteFailed;
        }
        for (int characterIndex = 0; characterIndex < Behavior.CharacterCount; characterIndex++)
        {
            if (!WriteUInt32(Behavior.Characters[characterIndex]) ||
                !WriteAnsiText(Behavior.Fixtures[characterIndex]))
            {
                return PacketResult.WriteFailed;
            }
        }
        if (!WriteInt32(Behavior.ScriptLineCount))
        {
            return PacketResult.WriteFailed;
        }
        for (int stringIndex = 0; stringIndex < Behavior.ScriptLineCount; stringIndex++)
        {
            if (!WriteAnsiText(Behavior.ScriptLines[stringIndex]) ||
                !WriteInt32((int)Behavior.ScriptLineTypes[stringIndex]))
            {
                return PacketResult.WriteFailed;
            }
        }
        if (!WriteInt32((int)Behavior.OfferKind) ||
            !WriteUInt32(Behavior.User) ||
            !WriteInt32((int)Behavior.ResponseType) ||
            !WriteFormattedText(Behavior.OfferText) ||
            !WriteFormattedText(Behavior.OfferInformation) ||
            !WriteUInt32(Behavior.Rtc))
        {
            return PacketResult.WriteFailed;
        }
        WriteSizeAt(sizeAt);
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

        bool ReadFlag(ref bool flag)
        {
            byte value = 0;
            if (!ReadByte(ref value))
            {
                return false;
            }
            flag = value == 1;
            return true;
        }

        uint end = Cursor.Size + size;
        uint characterCount = 0;
        if (!ReadUInt32(ref Behavior.Id) ||
            !ReadId(ref Behavior.Room) ||
            !ReadFlag(ref Behavior.PlaceEntities) ||
            !ReadFlag(ref Behavior.Autoplay) ||
            !ReadFlag(ref Behavior.Skippable) ||
            !ReadId(ref Behavior.RelocateLocation) ||
            !ReadId(ref Behavior.StartRoom) ||
            !ReadFlag(ref Behavior.BindCharacter) ||
            !ReadUInt32(ref characterCount))
        {
            return Cursor.Error;
        }
        if (characterCount > Behavior.Characters.Length)
        {
            return PacketResult.TooLong;
        }
        Behavior.CharacterCount = (int)characterCount;
        for (int characterIndex = 0; characterIndex < Behavior.CharacterCount; characterIndex++)
        {
            if (!ReadUInt32(ref Behavior.Characters[characterIndex]) ||
                !ReadAnsiText(ref Behavior.Fixtures[characterIndex]))
            {
                return Cursor.Error;
            }
        }
        uint stringCount = 0;
        if (!ReadUInt32(ref stringCount))
        {
            return Cursor.Error;
        }
        if (stringCount > Behavior.ScriptLines.Length)
        {
            return PacketResult.TooLong;
        }
        Behavior.ScriptLineCount = (int)stringCount;
        for (int stringIndex = 0; stringIndex < Behavior.ScriptLineCount; stringIndex++)
        {
            if (!ReadAnsiText(ref Behavior.ScriptLines[stringIndex]) ||
                !ReadEnum(ref Behavior.ScriptLineTypes[stringIndex]))
            {
                return Cursor.Error;
            }
        }
        if (!ReadEnum(ref Behavior.OfferKind) ||
            !ReadUInt32(ref Behavior.User) ||
            !ReadEnum(ref Behavior.ResponseType) ||
            !ReadFormattedText(Behavior.OfferText) ||
            !ReadFormattedText(Behavior.OfferInformation) ||
            !ReadUInt32(ref Behavior.Rtc))
        {
            return Cursor.Error;
        }
        if (Cursor.Size != end)
        {
            return PacketResult.InvalidArgument;
        }
        return EndRead(ref read);
    }
}
