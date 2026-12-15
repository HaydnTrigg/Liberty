using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterSolarGroup : MissionSolar
{
    public EncounterSolarGroup()
    {
        Attitude = EncounterGroup.NoAttitude;
        Kind = SolarKind.None;
        System = SystemId.None;
        HitPoints = -1;
    }

    public float Attitude;
    [AllowNull]
    public KillableSolar Solar
    {
        get => field ?? throw new InvalidOperationException("The solar group has no killable solar.");
        set;
    }
    public SolarKind Kind;
    public new SystemId System;
    public bool IsTarget;
    public int HitPoints;
    public List<EncounterObjectPart> Parts = new();
}
