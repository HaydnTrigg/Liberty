
namespace Liberty.Game.Server;

public static partial class BaseGroupMessage
{
    public enum Type
    {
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
        return members.size() >= 8;
    }

    protected uint id;
    protected StdSet<uint> members = new();
    protected StdSet<uint> invites = new();
    protected static uint s_uiGroupID;
}
