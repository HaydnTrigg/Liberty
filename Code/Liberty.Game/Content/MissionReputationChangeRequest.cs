namespace Liberty.Game.Content;

public class MissionReputationChangeRequest
{
    public MissionReputationChangeRequest()
    {
        Offered = false;
        Pending = false;
        System = 0;
    }

    public bool Offered;

    public bool Pending;

    public uint System;

    public VectorSet<uint> Groups = new();

    public void CopyFrom(MissionReputationChangeRequest other)
    {
        Offered = other.Offered;
        Pending = other.Pending;
        System = other.System;
        Groups.Clear();
        Groups.AddRange(other.Groups);
    }
}
