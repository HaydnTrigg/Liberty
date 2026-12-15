using System.Collections.Generic;

namespace Liberty.Game.Content;

public class MissionSolar
{
    public MissionSolar()
    {
        Id = ObjectId.None;
        State = MissionSolarState.NotMade;
        HasPilot = false;
        Radius = 150.0f;
        Archetype = ArchetypeId.None;
        System = SystemId.None;
        Loadout = 0;
        Faction = ReputationGroupId.None;
        Base = BaseId.None;
        Voice = 0;
        Visit = default;
    }

    public ObjectId Id;

    public MissionSolarState State;

    public ShipAi.Personality Personality = new();

    public bool HasPilot;

    public float Radius;

    public string Name { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public Transform Transform = Transform.Identity;

    public ArchetypeId Archetype;

    public SystemId System;

    public uint Loadout;

    public ReputationGroupId Faction;

    public BaseId Base;

    public uint Voice;

    public List<uint> Labels = new();

    public Costume Costume = new();

    public FormattedText Text = new();

    public VisitState Visit;

    protected virtual void Destruct()
    {
        Text.Delete();
    }

    public void Delete() => Destruct();

    public bool HasLabel(uint label)
    {
        return Labels.Contains(label);
    }
}
