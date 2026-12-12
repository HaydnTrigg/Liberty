namespace Liberty.Game.Network;

public class ServerGameflowUpdateAmbientScriptPacket : Packet
{
    public AmbientScriptProperties Script = new();

    public ServerGameflowUpdateAmbientScriptPacket()
    {
        SetType(ServerPacketType.GameflowUpdateAmbientScript);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PacketResult.WriteFailed;
        }

        int sizeAt = Cursor.Position;
        if (!WriteUInt32(0) ||
            !WriteUInt32(Script.Id) ||
            !WriteUInt32(Script.Room) ||
            !WriteUInt32(Script.Type) ||
            !WriteBool(Script.Loop) ||
            !WriteAnsiText(Script.Name))
        {
            return PacketResult.WriteFailed;
        }
        WriteSizeAt(sizeAt);
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return Cursor.Error;
        }

        uint end = Cursor.Size + size;
        byte loop = 0;
        if (!ReadUInt32(ref Script.Id) ||
            !ReadUInt32(ref Script.Room) ||
            !ReadUInt32(ref Script.Type) ||
            !ReadByte(ref loop) ||
            !ReadAnsiText(ref Script.Name))
        {
            return Cursor.Error;
        }
        if (Cursor.Size != end)
        {
            return PacketResult.InvalidArgument;
        }
        Script.Loop = loop == 1;
        return EndRead(ref read);
    }
}
