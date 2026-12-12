namespace Liberty.Game.Network;

public class CommonSetInterfaceStatePacket : Packet
{
    public int State = 0;

    public CommonSetInterfaceStatePacket()
    {
        SetType(CommonPacketType.SetInterfaceState);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(sizeof(int)) ||
            !WriteInt32(State))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size))
        {
            return Cursor.Error;
        }
        if (size != sizeof(int))
        {
            return PacketResult.InvalidArgument;
        }
        if (!ReadInt32(ref State))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
