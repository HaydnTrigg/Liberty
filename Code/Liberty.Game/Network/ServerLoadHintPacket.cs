namespace Liberty.Game.Network;

public class ServerLoadHintPacket : Packet
{
    public CostumeHint Hint = new();

    public ServerLoadHintPacket()
    {
        SetType(ServerPacketType.LoadHint);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        ref Costume costume = ref Hint.Costume;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Hint.Type) ||
            !WriteUInt32(costume.Head) ||
            !WriteUInt32(costume.Body) ||
            !WriteUInt32(costume.LeftHand) ||
            !WriteUInt32(costume.RightHand) ||
            !WriteInt32(costume.AccessoryCount) ||
            !WriteUInt32s(costume.Accessories, (uint)costume.AccessoryCount))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ref Costume costume = ref Hint.Costume;
        uint accessoryCount = 0;
        if (!ReadUInt32(ref Hint.Type) ||
            !ReadUInt32(ref costume.Head) ||
            !ReadUInt32(ref costume.Body) ||
            !ReadUInt32(ref costume.LeftHand) ||
            !ReadUInt32(ref costume.RightHand) ||
            !ReadUInt32(ref accessoryCount))
        {
            return Cursor.Error;
        }

        if (Hint.Type != CostumeHint.HintType)
        {
            return PacketResult.InvalidArgument;
        }
        if (accessoryCount > Costume.MaxAccessories)
        {
            return PacketResult.TooLong;
        }
        uint[] accessoryIds = new uint[accessoryCount];
        bool accessoriesRead = ReadUInt32s(accessoryIds, accessoryCount);
        costume.SetAccessories(accessoryIds);
        if (!accessoriesRead)
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
