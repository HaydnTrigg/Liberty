using System.Collections.Generic;

namespace Liberty.Game.Network;

public class ServerMiscellaneousObjectUpdatePacket : Packet
{
    private const ushort GroupField = 0x0001;
    private const ushort MissionField = 0x0002;
    private const ushort PlayerField = 0x0004;
    private const ushort ShipField = 0x0008;
    private const ushort MessageOfTheDayField = 0x0010;
    private const ushort AffiliationField = 0x0020;
    private const ushort RankField = 0x0040;
    private const ushort SystemField = 0x0080;
    private const ushort FormationField = 0x0100;

    public ClientId? Player;
    public ObjectId? Ship;
    public ushort? Rank;
    public SystemId? System;
    public uint? Group;
    public (uint Id, ClientId SetBy)? Mission;
    public string? MessageOfTheDay;
    public ReputationGroupId? Affiliation;
    public List<ObjectId>? Formation;

    public ServerMiscellaneousObjectUpdatePacket()
    {
        SetType(PacketType.MiscellaneousObjectUpdate);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        int fields = (Ship != null ? ShipField : 0) | (Player != null ? PlayerField : 0) | (Group != null ? GroupField : 0) |
            (Mission != null ? MissionField : 0) | (MessageOfTheDay != null ? MessageOfTheDayField : 0) |
            (Affiliation != null ? AffiliationField : 0) | (Rank != null ? RankField : 0) |
            (System != null ? SystemField : 0) | (Formation != null ? FormationField : 0);
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt16((ushort)fields) ||
            (Ship is ObjectId ship && !WriteId(ship)) ||
            (Player is ClientId player && !WriteId(player)) ||
            (Group is uint group && !WriteUInt32(group)) ||
            (Mission is (uint id, ClientId setBy) && (!WriteUInt32(id) || !WriteId(setBy))))
        {
            return PacketResult.WriteFailed;
        }

        if (MessageOfTheDay != null)
        {
            ushort length = (ushort)MessageOfTheDay.Length;
            if (!WriteUInt16(length) ||
                !WriteChars(MessageOfTheDay, length))
            {
                return PacketResult.WriteFailed;
            }
        }

        if ((Affiliation is ReputationGroupId affiliation && !WriteId(affiliation)) ||
            (Rank is ushort rank && !WriteUInt16(rank)) ||
            (System is SystemId system && !WriteId(system)))
        {
            return PacketResult.WriteFailed;
        }

        if (Formation != null)
        {
            if (!WriteByte((byte)Formation.Count))
            {
                return PacketResult.WriteFailed;
            }
            foreach (ObjectId formationShip in Formation)
            {
                if (!WriteId(formationShip))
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
        ushort fields = 0;
        if (!ReadUInt16(ref fields) ||
            !ReadField(fields, ShipField, ref Ship) ||
            !ReadField(fields, PlayerField, ref Player) ||
            !ReadField(fields, GroupField, ref Group))
        {
            return Cursor.Error;
        }

        if ((fields & MissionField) != 0)
        {
            uint id = 0;
            ClientId setBy = ClientId.None;
            if (!ReadUInt32(ref id) ||
                !ReadId(ref setBy))
            {
                return Cursor.Error;
            }
            Mission = (id, setBy);
        }

        if ((fields & MessageOfTheDayField) != 0)
        {
            ushort length = 0;
            string text = "";
            if (!ReadUInt16(ref length) ||
                !ReadChars(ref text, length))
            {
                return Cursor.Error;
            }
            MessageOfTheDay = Text.BeforeNul(text);
        }

        if (!ReadField(fields, AffiliationField, ref Affiliation))
        {
            return Cursor.Error;
        }
        if ((fields & RankField) != 0)
        {
            ushort rank = 0;
            if (!ReadUInt16(ref rank))
            {
                return Cursor.Error;
            }
            Rank = rank;
        }
        if (!ReadField(fields, SystemField, ref System))
        {
            return Cursor.Error;
        }

        if ((fields & FormationField) != 0)
        {
            byte count = 0;
            if (!ReadByte(ref count))
            {
                return Cursor.Error;
            }
            Formation = new();
            for (uint shipIndex = 0; shipIndex < count; shipIndex++)
            {
                ObjectId formationShip = ObjectId.None;
                if (!ReadId(ref formationShip))
                {
                    return Cursor.Error;
                }
                Formation.Add(formationShip);
            }
        }
        return EndRead(ref read);
    }

    private bool ReadField(ushort fields, ushort field, ref uint? value)
    {
        if ((fields & field) == 0)
        {
            return true;
        }
        uint number = 0;
        if (!ReadUInt32(ref number))
        {
            return false;
        }
        value = number;
        return true;
    }

    private bool ReadField<T>(ushort fields, ushort field, ref T? value) where T : struct, IGameId<T>
    {
        uint? number = null;
        if (!ReadField(fields, field, ref number))
        {
            return false;
        }
        if (number is uint id)
        {
            value = T.Create(id);
        }
        return true;
    }
}
