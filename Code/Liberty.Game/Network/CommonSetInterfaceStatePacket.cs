using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class CommonSetInterfaceStatePacket : Packet
{
    public InterfaceState State;

    public CommonSetInterfaceStatePacket()
    {
        SetType(PacketType.SetInterfaceState);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(sizeof(int)) ||
            !WriteInt32((int)State))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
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
        int state = 0;
        if (!ReadInt32(ref state))
        {
            return Cursor.Error;
        }
        State = (InterfaceState)state;
        return EndRead(ref read);
    }
}
