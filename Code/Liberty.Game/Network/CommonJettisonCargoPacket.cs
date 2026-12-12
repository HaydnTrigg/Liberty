namespace Liberty.Game.Network;

public class CommonJettisonCargoPacket : Packet
{
    public uint Ship = 0;
    public ushort Slot = 0;
    public uint Count = 0;

    public CommonJettisonCargoPacket()
    {
        SetType(CommonPacketType.JettisonCargo);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteUInt16(Slot) ||
            !WriteUInt32(Count))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !ReadUInt16(ref Slot) ||
            !ReadUInt32(ref Count))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
