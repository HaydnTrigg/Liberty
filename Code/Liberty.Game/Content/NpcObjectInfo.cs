using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content;

public class NpcObjectInfo
{
    public CountedReference<ReputationInstance> Reputation = new();

    public BaseInfo? Base;

    public string Nickname { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public SystemInfo? System;

    public int HitPoints;

    public NpcObjectInfo()
    {
        Base = null;
        System = null;
        HitPoints = -1;
    }

    protected virtual void Destruct()
    {
        Reputation.Dispose();
    }

    public void Delete() => Destruct();
}
