using System.Collections.Generic;

namespace Liberty.Game.Network;

public class ServerCreateLootPacket : Packet
{
    public struct Item
    {
        public Item()
        {
        }

        public uint Id = 0;
        public uint ContentsArchetypeId = 0;
        public float ContentsHitPoints = 0.0f;
        public ushort Units = 0;
        public uint ArchetypeId = 0;
        public float HitPoints = 0.0f;
        public uint Name = 0;
        public PacketVector Position;
        public PacketVector Velocity;
        public PacketQuaternion Orientation = new();
        public bool Flagged = false;
        public bool Temporary = false;
    }

    public void AddItem(in ServerCreateLootPacket.Item item)
    {
        Items.Add(item);
    }

    public uint OwnerId = 0;
    public byte Reason = 0;
    public List<ServerCreateLootPacket.Item> Items = new();

    public ServerCreateLootPacket()
    {
        SetType(ServerPacketType.CreateLoot);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte count = (byte)Items.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(OwnerId) ||
            !WriteByte(Reason) ||
            !WriteByte(count))
        {
            return PacketResult.WriteFailed;
        }

        if (count > 0)
        {
            foreach (ServerCreateLootPacket.Item item in Items)
            {
                if (!WriteUInt32(item.Id) ||
                    !WriteUInt16(Archetype.LargeIdToSmallId(item.ContentsArchetypeId)) ||
                    !WriteSingle(item.ContentsHitPoints) ||
                    !WriteUInt16(item.Units) ||
                    !WriteUInt16(Archetype.LargeIdToSmallId(item.ArchetypeId)) ||
                    !WriteSingle(item.HitPoints) ||
                    !WriteUInt32(item.Name) ||
                    !WriteVector(item.Position) ||
                    !WriteBool(item.Flagged) ||
                    !WriteBool(item.Temporary))
                {
                    return PacketResult.WriteFailed;
                }
            }
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte count = 0;
        if (!ReadUInt32(ref OwnerId) ||
            !ReadByte(ref Reason) ||
            !ReadByte(ref count))
        {
            return Cursor.Error;
        }

        for (uint itemIndex = 0; itemIndex < count; itemIndex++)
        {
            ServerCreateLootPacket.Item item = new ServerCreateLootPacket.Item();
            ushort smallContentsId = 0;
            ushort smallArchetypeId = 0;
            if (!ReadUInt32(ref item.Id) ||
                !ReadUInt16(ref smallContentsId) ||
                !ReadSingle(ref item.ContentsHitPoints) ||
                !ReadUInt16(ref item.Units) ||
                !ReadUInt16(ref smallArchetypeId) ||
                !ReadSingle(ref item.HitPoints) ||
                !ReadUInt32(ref item.Name) ||
                !ReadVector(ref item.Position) ||
                !ReadBool(ref item.Flagged) ||
                !ReadBool(ref item.Temporary))
            {
                return Cursor.Error;
            }
            item.ContentsArchetypeId = Archetype.SmallIdToLargeId(smallContentsId);
            item.ArchetypeId = Archetype.SmallIdToLargeId(smallArchetypeId);
            Items.Add(item);
        }
        return EndRead(ref read);
    }
}
