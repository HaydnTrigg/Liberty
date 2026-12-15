using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Network;

public class ServerCreateLootPacket : Packet
{
    public struct Item
    {
        public Item()
        {
        }

        public ObjectId Id = ObjectId.None;
        public ArchetypeId ContentsArchetypeId = ArchetypeId.None;
        public float ContentsHitPoints = 0.0f;
        public ushort Units = 0;
        public ArchetypeId ArchetypeId = ArchetypeId.None;
        public float HitPoints = 0.0f;
        public StringId Name = StringId.None;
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

    public ObjectId OwnerId = ObjectId.None;
    public LootKind Reason = LootKind.None;
    public List<ServerCreateLootPacket.Item> Items = new();

    public ServerCreateLootPacket()
    {
        SetType(PacketType.CreateLoot);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte count = (byte)Items.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(OwnerId) ||
            !WriteByte((byte)Reason) ||
            !WriteByte(count))
        {
            return PacketResult.WriteFailed;
        }

        if (count > 0)
        {
            foreach (ServerCreateLootPacket.Item item in Items)
            {
                if (!WriteId(item.Id) ||
                    !WriteUInt16(Archetype.LargeIdToSmallId(item.ContentsArchetypeId)) ||
                    !WriteSingle(item.ContentsHitPoints) ||
                    !WriteUInt16(item.Units) ||
                    !WriteUInt16(Archetype.LargeIdToSmallId(item.ArchetypeId)) ||
                    !WriteSingle(item.HitPoints) ||
                    !WriteUInt32((uint)item.Name) ||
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

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte reason = 0;
        byte count = 0;
        if (!ReadId(ref OwnerId) ||
            !ReadByte(ref reason) ||
            !ReadByte(ref count))
        {
            return Cursor.Error;
        }

        for (uint itemIndex = 0; itemIndex < count; itemIndex++)
        {
            ServerCreateLootPacket.Item item = new ServerCreateLootPacket.Item();
            ushort smallContentsId = 0;
            ushort smallArchetypeId = 0;
            if (!ReadId(ref item.Id) ||
                !ReadUInt16(ref smallContentsId) ||
                !ReadSingle(ref item.ContentsHitPoints) ||
                !ReadUInt16(ref item.Units) ||
                !ReadUInt16(ref smallArchetypeId) ||
                !ReadSingle(ref item.HitPoints) ||
                !ReadEnum(ref item.Name) ||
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
        Reason = (LootKind)reason;
        return EndRead(ref read);
    }
}
