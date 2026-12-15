using System.Collections.Generic;

namespace Liberty.Game.Network;

public class ServerSetReputationPacket : Packet
{
    public FormattedText FirstName = new();
    public FormattedText SecondName = new();
    public float Attitude = 0.0f;
    public List<ReputationRelation> Relations = new();
    public uint Reputation = 0;
    public ReputationGroupId Affiliation = ReputationGroupId.None;
    public string? Name;

    public ServerSetReputationPacket()
    {
        SetType(PacketType.SetReputation);
    }

    public void SetName(string name)
    {
        if (name.Length > 0)
        {
            Name = name;
        }
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        SetReputationFlags flags = 0;
        if (Affiliation != ReputationGroupId.None)
        {
            flags = SetReputationFlags.Affiliation;
        }

        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte((byte)flags) ||
            !WriteUInt32(Reputation) ||
            (flags.HasFlag(SetReputationFlags.Affiliation) && !WriteId(Affiliation)) ||
            !WriteSingle(Attitude))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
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
            if (!ReadId(ref Affiliation))
            {
                return Cursor.Error;
            }
        }
        else
        {
            Affiliation = ReputationGroupId.None;
        }

        if (!ReadSingle(ref Attitude))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
