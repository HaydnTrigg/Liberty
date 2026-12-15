using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class CommonPlayerTradePacket : Packet
{
    public PlayerTradeEvent Event = 0;
    public TradeResult Reason = TradeResult.Stopped;
    public uint Target = 0;
    public uint Money = 0;
    public bool Accept = false;
    public ArchetypeId ArchetypeId = new ArchetypeId(0xFFFFFFFF);
    public uint Count = 0;
    public float Status = 0.0f;
    public ushort Id = 0;

    public CommonPlayerTradePacket()
    {
        SetType(PacketType.PlayerTrade);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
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
                done = WriteId(ArchetypeId) &&
                    WriteUInt32(Count) &&
                    WriteSingle(Status) &&
                    WriteUInt16(Id) &&
                    (!isServer || WriteUInt32(Target));
                break;

            case PlayerTradeEvent.RemoveEquipment:
                done = WriteId(ArchetypeId) &&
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

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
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
                uint reason = 0;
                done = ReadSByte(ref reason);
                Reason = (TradeResult)reason;
                break;

            case PlayerTradeEvent.SetMoney:
                done = ReadUInt32(ref Money) &&
                    (!isClient || ReadUInt32(ref Target));
                break;

            case PlayerTradeEvent.AddEquipment:
                done = ReadId(ref ArchetypeId) &&
                    ReadUInt32(ref Count) &&
                    ReadSingle(ref Status) &&
                    ReadUInt16(ref Id) &&
                    (!isClient || ReadUInt32(ref Target));
                break;

            case PlayerTradeEvent.RemoveEquipment:
                done = ReadId(ref ArchetypeId) &&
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
