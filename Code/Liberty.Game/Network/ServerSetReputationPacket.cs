using System.Collections.Generic;

namespace Liberty.Game.Network;

public class ServerSetReputationPacket : Packet
{
    public FormattedText FirstName = new();
    public FormattedText SecondName = new();
    public float Attitude = 0.0f;
    public List<ReputationRelation> Relations = new();
    public uint Reputation = 0;
    public uint Affiliation = 0xFFFFFFFF;
    public string? Name;

    public ServerSetReputationPacket()
    {
        SetType(ServerPacketType.SetReputation);
    }

    public void SetName(string name)
    {
        if (name.Length > 0)
        {
            Name = name;
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        SetReputationFlags flags = 0;
        if (Affiliation != 0xFFFFFFFF)
        {
            flags = SetReputationFlags.Affiliation;
        }

        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte((byte)flags) ||
            !WriteUInt32(Reputation) ||
            (flags.HasFlag(SetReputationFlags.Affiliation) && !WriteUInt32(Affiliation)) ||
            !WriteSingle(Attitude))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte bits = 0;
        if (!ReadByte(ref bits) ||
            !ReadUInt32(ref Reputation))
        {
            return Cursor.Error;
        }
        SetReputationFlags flags = (SetReputationFlags)bits;
        if (flags.HasFlag(SetReputationFlags.Affiliation))
        {
            if (!ReadUInt32(ref Affiliation))
            {
                return Cursor.Error;
            }
        }
        else
        {
            Affiliation = 0xFFFFFFFF;
        }

        if (!ReadSingle(ref Attitude))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
