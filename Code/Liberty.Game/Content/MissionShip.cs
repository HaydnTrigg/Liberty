using System.Collections.Generic;
using Liberty.Game.Content.MetaBehaviors;

namespace Liberty.Game.Content;

public class MissionShip
{
    public MissionShip()
    {
        Jumper = false;
        OriginalJumpFlag = false;
        ObjectListPriority = ShipAi.DirectivePriority.HoldFire;
        RandomName = false;
        HitPoints = -1;
        InitialHitPoints = -1;
        Radius = 7.0f;
    }

    protected virtual void Destruct()
    {
        Behavior.Release();
        Objectives.Clear();
    }

    public void Delete() => Destruct();

    public string Nickname { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public IdString NpcNickname = new();

    public List<uint> Labels = new();

    public bool Jumper;

    public bool OriginalJumpFlag;

    public ShipAi.DirectivePriority ObjectListPriority;

    public bool RandomName;

    public IdString InitialObjectives = new();

    public DirectiveList Objectives = new();

    public IdString InitialMetaBehavior = new();

    public CountedReference<MetaBehavior> Behavior = new();

    public List<GoodCount> Cargo = new();

    public int HitPoints;

    public int InitialHitPoints;

    public float Radius;

    public MissionShip Clone()
    {
        MissionShip copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionShip other)
    {
        Nickname = other.Nickname;
        NpcNickname = other.NpcNickname;
        Labels.Clear();
        Labels.AddRange(other.Labels);
        Jumper = other.Jumper;
        OriginalJumpFlag = other.OriginalJumpFlag;
        ObjectListPriority = other.ObjectListPriority;
        RandomName = other.RandomName;
        InitialObjectives = other.InitialObjectives;
        Objectives.CopyFrom(other.Objectives);
        InitialMetaBehavior = other.InitialMetaBehavior;
        Behavior.Assign(other.Behavior);
        Cargo.Clear();
        Cargo.AddRange(other.Cargo);
        HitPoints = other.HitPoints;
        InitialHitPoints = other.InitialHitPoints;
        Radius = other.Radius;
    }
}
