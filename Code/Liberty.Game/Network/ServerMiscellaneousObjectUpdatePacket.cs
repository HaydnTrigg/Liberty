using System.Collections.Generic;

namespace Liberty.Game.Network;

public class ServerMiscellaneousObjectUpdatePacket : Packet
{
    public MiscellaneousObjectFields Flags = 0;
    public uint Player = 0;
    public uint Ship = 0;
    public ushort Rank = 0;
    public uint System = 0;
    public uint Group = 0;
    public uint Mission = 0;
    public uint SetBy = 0;
    public string MessageOfTheDay = "";
    public uint Affiliation = 0xFFFFFFFF;
    public List<uint> Formation = new();

    public ServerMiscellaneousObjectUpdatePacket()
    {
        SetType(ServerPacketType.MiscellaneousObjectUpdate);
    }

    public void SetShip(uint ship)
    {
        Flags |= MiscellaneousObjectFields.Ship;
        this.Ship = ship;
    }

    public void SetPlayer(uint player)
    {
        Flags |= MiscellaneousObjectFields.Player;
        this.Player = player;
    }

    public void SetAffiliation(uint affiliation)
    {
        Flags |= MiscellaneousObjectFields.Affiliation;
        this.Affiliation = affiliation;
    }

    public void SetGroup(uint group)
    {
        Flags |= MiscellaneousObjectFields.Group;
        this.Group = group;
    }

    public void SetMission(uint mission, uint setBy)
    {
        Flags |= MiscellaneousObjectFields.Mission;
        this.Mission = mission;
        this.SetBy = setBy;
    }

    public void SetMessageOfTheDay(string messageOfTheDay)
    {
        Flags |= MiscellaneousObjectFields.Motd;
        this.MessageOfTheDay = messageOfTheDay;
    }

    public void SetSystem(uint system)
    {
        Flags |= MiscellaneousObjectFields.System;
        this.System = system;
    }

    public void SetRank(ushort rank)
    {
        Flags |= MiscellaneousObjectFields.Rank;
        this.Rank = rank;
    }

    public void AddFormationShip(uint formationShip)
    {
        Flags |= MiscellaneousObjectFields.Formation;
        Formation.Add(formationShip);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt16((ushort)Flags) ||
            (Flags.HasFlag(MiscellaneousObjectFields.Ship) && !WriteUInt32(Ship)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.Player) && !WriteUInt32(Player)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.Group) && !WriteUInt32(Group)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.Mission) && (!WriteUInt32(Mission) || !WriteUInt32(SetBy))))
        {
            return PacketResult.WriteFailed;
        }

        if (Flags.HasFlag(MiscellaneousObjectFields.Motd))
        {
            ushort length = (ushort)MessageOfTheDay.Length;
            if (!WriteUInt16(length) ||
                !WriteChars(MessageOfTheDay, length))
            {
                return PacketResult.WriteFailed;
            }
        }

        if ((Flags.HasFlag(MiscellaneousObjectFields.Affiliation) && !WriteUInt32(Affiliation)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.Rank) && !WriteUInt16(Rank)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.System) && !WriteUInt32(System)))
        {
            return PacketResult.WriteFailed;
        }

        if (Flags.HasFlag(MiscellaneousObjectFields.Formation))
        {
            if (!WriteByte((byte)Formation.Count))
            {
                return PacketResult.WriteFailed;
            }
            foreach (uint formationShip in Formation)
            {
                if (!WriteUInt32(formationShip))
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
        ushort bits = 0;
        if (!ReadUInt16(ref bits))
        {
            return Cursor.Error;
        }
        Flags = (MiscellaneousObjectFields)bits;
        if ((Flags.HasFlag(MiscellaneousObjectFields.Ship) && !ReadUInt32(ref Ship)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.Player) && !ReadUInt32(ref Player)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.Group) && !ReadUInt32(ref Group)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.Mission) && (!ReadUInt32(ref Mission) || !ReadUInt32(ref SetBy))))
        {
            return Cursor.Error;
        }

        if (Flags.HasFlag(MiscellaneousObjectFields.Motd))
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

        if ((Flags.HasFlag(MiscellaneousObjectFields.Affiliation) && !ReadUInt32(ref Affiliation)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.Rank) && !ReadUInt16(ref Rank)) ||
            (Flags.HasFlag(MiscellaneousObjectFields.System) && !ReadUInt32(ref System)))
        {
            return Cursor.Error;
        }

        if (Flags.HasFlag(MiscellaneousObjectFields.Formation))
        {
            byte count = 0;
            if (!ReadByte(ref count))
            {
                return Cursor.Error;
            }
            for (uint shipIndex = 0; shipIndex < count; shipIndex++)
            {
                uint formationShip = 0;
                if (!ReadUInt32(ref formationShip))
                {
                    return Cursor.Error;
                }
                Formation.Add(formationShip);
            }
        }
        return EndRead(ref read);
    }
}
