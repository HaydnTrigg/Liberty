namespace Liberty.Game.Network;

public class ServerDamageObjectPacket : Packet
{
    public void GetDamage(DamageList list)
    {
        list.CopyFrom(Damage);
    }

    public void SetDamage(DamageList list)
    {
        Damage.CopyFrom(list);
    }

    public uint Object = 0;
    public DamageList Damage = new();

    public ServerDamageObjectPacket()
    {
        SetType(ServerPacketType.DamageObject);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Object) ||
            !WriteBool(Damage.Destroyed) ||
            !WriteInt32((int)Damage.Cause) ||
            !WriteUInt32(Damage.InflictorId) ||
            !WriteUInt16((ushort)Damage.DamageEntries.Count))
        {
            return PacketResult.WriteFailed;
        }
        foreach (DamageEntry entry in Damage.DamageEntries)
        {
            if (!WriteUInt16(entry.SubObjectId) ||
                !WriteByte((byte)entry.Fate) ||
                !WriteSingle(entry.Health))
            {
                return PacketResult.WriteFailed;
            }
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort count = 0;
        int cause = 0;
        if (!ReadUInt32(ref Object) ||
            !ReadBool(ref Damage.Destroyed) ||
            !ReadInt32(ref cause))
        {
            return Cursor.Error;
        }
        Damage.Cause = (DamageCause)cause;
        if (!ReadUInt32(ref Damage.InflictorId) ||
            !ReadUInt16(ref count))
        {
            return Cursor.Error;
        }
        for (uint entryIndex = 0; entryIndex < count; entryIndex++)
        {
            DamageEntry entry = new DamageEntry();
            byte fate = 0;
            if (!ReadUInt16(ref entry.SubObjectId) ||
                !ReadByte(ref fate) ||
                !ReadSingle(ref entry.Health))
            {
                return Cursor.Error;
            }
            entry.Fate = (DamageEntry.SubObjectFate)fate;
            Damage.DamageEntries.Add(entry);
        }
        return EndRead(ref read);
    }
}
