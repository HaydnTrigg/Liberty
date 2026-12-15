namespace Liberty.Game.Network;

public class ServerGameflowUpdateCharacterPacket : Packet
{
    public CharacterProperties Character = new();

    public ServerGameflowUpdateCharacterPacket()
    {
        SetType(PacketType.GameflowUpdateCharacter);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PacketResult.WriteFailed;
        }

        int sizeAt = Cursor.Position;
        ref Costume costume = ref Character.Costume;
        if (!WriteUInt32(0) ||
            !WriteUInt32(Character.Id) ||
            !WriteId(Character.Client) ||
            !WriteId(Character.Room) ||
            !WriteUInt32((uint)Character.IndividualName) ||
            !WriteId(Character.Affiliation) ||
            !WriteWideText(Character.Name) ||
            !WriteUInt32(costume.Head) ||
            !WriteUInt32(costume.Body) ||
            !WriteUInt32(costume.LeftHand) ||
            !WriteUInt32(costume.RightHand) ||
            !WriteInt32(costume.AccessoryCount) ||
            !WriteUInt32s(costume.Accessories, (uint)costume.AccessoryCount) ||
            !WriteAnsiText(Character.Script) ||
            !WriteInt32(Character.Behavior) ||
            !WriteAnsiText(Character.Placement) ||
            !WriteInt32((int)Character.Occupancy) ||
            !WriteInt32((int)Character.Posture) ||
            !WriteUInt32(Character.Voice))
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

        uint end = Cursor.Size + size;
        ref Costume costume = ref Character.Costume;
        uint accessoryCount = 0;
        if (!ReadUInt32(ref Character.Id) ||
            !ReadId(ref Character.Client) ||
            !ReadId(ref Character.Room) ||
            !ReadEnum(ref Character.IndividualName) ||
            !ReadId(ref Character.Affiliation) ||
            !ReadWideText(ref Character.Name) ||
            !ReadUInt32(ref costume.Head) ||
            !ReadUInt32(ref costume.Body) ||
            !ReadUInt32(ref costume.LeftHand) ||
            !ReadUInt32(ref costume.RightHand) ||
            !ReadUInt32(ref accessoryCount))
        {
            return Cursor.Error;
        }
        if (accessoryCount > Costume.MaxAccessories)
        {
            return PacketResult.TooLong;
        }
        uint[] accessoryIds = new uint[accessoryCount];
        bool accessoriesRead = ReadUInt32s(accessoryIds, accessoryCount);
        costume.SetAccessories(accessoryIds);
        if (!accessoriesRead ||
            !ReadAnsiText(ref Character.Script) ||
            !ReadInt32(ref Character.Behavior) ||
            !ReadAnsiText(ref Character.Placement) ||
            !ReadEnum(ref Character.Occupancy) ||
            !ReadEnum(ref Character.Posture) ||
            !ReadUInt32(ref Character.Voice))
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
