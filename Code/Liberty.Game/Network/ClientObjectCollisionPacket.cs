namespace Liberty.Game.Network;

public class ClientObjectCollisionPacket : Packet
{
    public ObjectId Target = ObjectId.None;
    public ushort SubObject = 0;
    public ObjectId Attacker = ObjectId.None;
    public float Damage = 0.0f;

    public ClientObjectCollisionPacket()
    {
        SetType(PacketType.ObjectCollision);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Target) ||
            !WriteUInt16(SubObject) ||
            !WriteId(Attacker) ||
            !WriteSingle(Damage))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Target) ||
            !ReadUInt16(ref SubObject) ||
            !ReadId(ref Attacker) ||
            !ReadSingle(ref Damage))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
