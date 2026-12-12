using System.Collections.Generic;

namespace Liberty.Game.Content;

public class MissionSolar
{
    public MissionSolar()
    {
        Id = 0;
        State = 0;
        HasPilot = false;
        Radius = 150.0f;
        Archetype = 0;
        System = 0;
        Loadout = 0;
        Faction = unchecked((uint)-1);
        Base = 0;
        Voice = 0;
        Visit = 0;
    }

    public uint Id;

    public int State;

    public ShipAi.Personality Personality = new();

    public bool HasPilot;

    public float Radius;

    public string Name { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public Transform Transform = Transform.Identity;

    public uint Archetype;

    public uint System;

    public uint Loadout;

    public uint Faction;

    public uint Base;

    public uint Voice;

    public List<uint> Labels = new();

    public Costume Costume = new();

    public FormattedText Text = new();

    public VisitFlags Visit;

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
