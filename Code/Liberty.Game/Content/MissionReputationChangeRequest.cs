namespace Liberty.Game.Content;

public class MissionReputationChangeRequest
{
    public MissionReputationChangeRequest()
    {
        Offered = false;
        Pending = false;
        System = SystemId.None;
    }

    public bool Offered;

    public bool Pending;

    public SystemId System;

    public VectorSet<ReputationGroupId> Groups = new();

    public void CopyFrom(MissionReputationChangeRequest other)
    {
        Offered = other.Offered;
        Pending = other.Pending;
        System = other.System;
        Groups.Clear();
        Groups.AddRange(other.Groups);
    }
}
