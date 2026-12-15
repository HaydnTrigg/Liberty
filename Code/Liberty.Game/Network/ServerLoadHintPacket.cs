namespace Liberty.Game.Network;

public class ServerLoadHintPacket : Packet
{
    private const uint CostumeKind = 1;

    public Costume Costume = new();

    public ServerLoadHintPacket()
    {
        SetType(PacketType.LoadHint);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(CostumeKind) ||
            !WriteUInt32(Costume.Head) ||
            !WriteUInt32(Costume.Body) ||
            !WriteUInt32(Costume.LeftHand) ||
            !WriteUInt32(Costume.RightHand) ||
            !WriteInt32(Costume.AccessoryCount) ||
            !WriteUInt32s(Costume.Accessories, (uint)Costume.AccessoryCount))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint kind = 0;
        uint accessoryCount = 0;
        if (!ReadUInt32(ref kind) ||
            !ReadUInt32(ref Costume.Head) ||
            !ReadUInt32(ref Costume.Body) ||
            !ReadUInt32(ref Costume.LeftHand) ||
            !ReadUInt32(ref Costume.RightHand) ||
            !ReadUInt32(ref accessoryCount))
        {
            return Cursor.Error;
        }

        if (kind != CostumeKind)
        {
            return PacketResult.InvalidArgument;
        }
        if (accessoryCount > Costume.MaxAccessories)
        {
            return PacketResult.TooLong;
        }
        uint[] accessoryIds = new uint[accessoryCount];
        bool accessoriesRead = ReadUInt32s(accessoryIds, accessoryCount);
        Costume.SetAccessories(accessoryIds);
        if (!accessoriesRead)
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
