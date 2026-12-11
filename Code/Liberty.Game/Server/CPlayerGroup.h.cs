
namespace Liberty.Game.Server;

public enum GroupMessageType
{
    INVITE = 0,
    LEAVE = 1,
    JOIN = 2,
    INVITE_SENT = 3,
    INVITED = 4,
    JOINED = 5,
    MEMBER_ADDED = 6,
    YOU_LEFT = 7,
    MEMBER_LEFT = 8,
    INVITE_SELF = 9,
    INVITE_FULL = 10,
    INVITE_MEMBER = 11,
    JOIN_SELF = 12,
    NOT_INVITED = 13,
    JOIN_MEMBER = 14,
    ON_MISSION = 15,
    JOIN_FULL = 16,
    NOT_IN_GROUP = 18,
    MEMBER_DIED = 20,
}

public struct GroupMessage
{
    public const int SIZE = 8;

    public GroupMessageType type;
    public uint client;

    public readonly byte[] ToBytes()
    {
        byte[] bytes = new byte[SIZE];
        global::System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes, (int)type);
        global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(global::System.MemoryExtensions.AsSpan(bytes, 4), client);
        return bytes;
    }

    public static GroupMessage FromBytes(global::System.ReadOnlySpan<byte> bytes)
    {
        return new GroupMessage
        {
            type = (GroupMessageType)global::System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes),
            client = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]),
        };
    }
}

public partial class CMissionObjectives : FLPACKET_SETMISSIONOBJECTIVES
{
    public CMissionObjectives()
    {
        missionId = 0;
        objectiveCount = 0;
        missionType = 0;
        objectives = null;
    }
}

public partial class CSetMissionMessage : FLPACKET_SETMISSIONMESSAGE
{
}

public partial class CPlayerGroup
{
    public uint GetID()
    {
        return id;
    }

    public bool IsFull()
    {
        return members.Count >= 8;
    }

    protected uint id;
    protected global::System.Collections.Generic.SortedSet<uint> members = new();
    protected global::System.Collections.Generic.SortedSet<uint> invites = new();
}

public sealed partial class ServerModule
{
    internal uint s_uiGroupID;
}
