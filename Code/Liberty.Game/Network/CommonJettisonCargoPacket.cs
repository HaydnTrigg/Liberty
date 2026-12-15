namespace Liberty.Game.Network;

public class CommonJettisonCargoPacket : Packet
{
    public ObjectId Ship = ObjectId.None;
    public ushort Slot = 0;
    public uint Count = 0;

    public CommonJettisonCargoPacket()
    {
        SetType(PacketType.JettisonCargo);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Ship) ||
            !WriteUInt16(Slot) ||
            !WriteUInt32(Count))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Ship) ||
            !ReadUInt16(ref Slot) ||
            !ReadUInt32(ref Count))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
