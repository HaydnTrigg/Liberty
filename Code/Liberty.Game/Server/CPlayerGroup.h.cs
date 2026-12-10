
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
        unknown00 = 0;
        objectiveCount = 0;
        unknown3C = 0;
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
    protected static StdMap<uint, CPlayerGroup?> s_GroupIDToGroupPtrMap = new();
    protected static uint s_uiGroupID;
}
