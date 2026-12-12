namespace Liberty.Game.Network;

public class CommonPlayerTradePacket : Packet
{
    public PlayerTradeEvent Event = 0;
    public uint Reason = 0;
    public uint Target = 0;
    public uint Money = 0;
    public bool Accept = false;
    public uint ArchetypeId = 0xFFFFFFFF;
    public uint Count = 0;
    public float Status = 0.0f;
    public ushort Id = 0;

    public CommonPlayerTradePacket()
    {
        SetType(CommonPacketType.PlayerTrade);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte((byte)Event))
        {
            return PacketResult.WriteFailed;
        }

        bool isServer = GameMode.IsMultiplayerServer();
        bool done = true;
        switch (Event)
        {
            case PlayerTradeEvent.Initiate:
            case PlayerTradeEvent.Request:
            case PlayerTradeEvent.StopRequest:
                done = WriteUInt32(Target);
                break;

            case PlayerTradeEvent.Terminate:
                done = WriteSByte((sbyte)Reason);
                break;

            case PlayerTradeEvent.SetMoney:
                done = WriteUInt32(Money) &&
                    (!isServer || WriteUInt32(Target));
                break;

            case PlayerTradeEvent.AddEquipment:
                done = WriteUInt32(ArchetypeId) &&
                    WriteUInt32(Count) &&
                    WriteSingle(Status) &&
                    WriteUInt16(Id) &&
                    (!isServer || WriteUInt32(Target));
                break;

            case PlayerTradeEvent.RemoveEquipment:
                done = WriteUInt32(ArchetypeId) &&
                    WriteUInt32(Count) &&
                    WriteUInt16(Id) &&
                    (!isServer || WriteUInt32(Target));
                break;

            case PlayerTradeEvent.Accept:
                done = WriteBool(Accept);
                break;
        }

        if (!done)
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte eventByte = 0;
        if (!ReadByte(ref eventByte))
        {
            return Cursor.Error;
        }
        Event = (PlayerTradeEvent)eventByte;

        bool isClient = !GameMode.IsMultiplayerServer();
        bool done = true;
        switch (Event)
        {
            case PlayerTradeEvent.Initiate:
            case PlayerTradeEvent.Request:
            case PlayerTradeEvent.StopRequest:
                done = ReadUInt32(ref Target);
                break;

            case PlayerTradeEvent.Terminate:
                done = ReadSByte(ref Reason);
                break;

            case PlayerTradeEvent.SetMoney:
                done = ReadUInt32(ref Money) &&
                    (!isClient || ReadUInt32(ref Target));
                break;

            case PlayerTradeEvent.AddEquipment:
                done = ReadUInt32(ref ArchetypeId) &&
                    ReadUInt32(ref Count) &&
                    ReadSingle(ref Status) &&
                    ReadUInt16(ref Id) &&
                    (!isClient || ReadUInt32(ref Target));
                break;

            case PlayerTradeEvent.RemoveEquipment:
                done = ReadUInt32(ref ArchetypeId) &&
                    ReadUInt32(ref Count) &&
                    ReadUInt16(ref Id) &&
                    (!isClient || ReadUInt32(ref Target));
                break;

            case PlayerTradeEvent.Accept:
                done = ReadBool(ref Accept);
                break;
        }

        if (!done)
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
