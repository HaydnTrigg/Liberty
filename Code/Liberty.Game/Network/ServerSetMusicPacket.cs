namespace Liberty.Game.Network;

public class ServerSetMusicPacket : Packet
{
    public uint SpaceMusic = 0;
    public uint DangerMusic = 0;
    public uint BattleMusic = 0;
    public uint OverrideMusic = 0;
    public bool PlayOnce = false;
    public float CrossFadeDuration = 0.0f;

    public ServerSetMusicPacket()
    {
        SetType(PacketType.SetMusic);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(SpaceMusic) ||
            !WriteUInt32(DangerMusic) ||
            !WriteUInt32(BattleMusic) ||
            !WriteUInt32(OverrideMusic) ||
            !WriteBool(PlayOnce) ||
            !WriteSingle(CrossFadeDuration))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref SpaceMusic) ||
            !ReadUInt32(ref DangerMusic) ||
            !ReadUInt32(ref BattleMusic) ||
            !ReadUInt32(ref OverrideMusic) ||
            !ReadBool(ref PlayOnce) ||
            !ReadSingle(ref CrossFadeDuration))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
