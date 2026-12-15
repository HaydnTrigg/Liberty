using System.Collections.Generic;

namespace Liberty.Game.Network;

public class CollisionGroupListPacket : Packet
{
    public List<CollisionGroupState> Groups = new();

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt16((ushort)Groups.Count))
        {
            return PacketResult.WriteFailed;
        }
        foreach (CollisionGroupState group in Groups)
        {
            if (!WriteUInt16(group.Id) ||
                !WriteSingle(group.Health))
            {
                return PacketResult.WriteFailed;
            }
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        Groups.Clear();

        ushort count = 0;
        if (!ReadUInt16(ref count))
        {
            return Cursor.Error;
        }
        for (ushort groupIndex = 0; groupIndex < count; groupIndex++)
        {
            CollisionGroupState group = default;
            if (!ReadUInt16(ref group.Id) ||
                !ReadSingle(ref group.Health))
            {
                return Cursor.Error;
            }
            Groups.Add(group);
        }
        return EndRead(ref read);
    }
}
