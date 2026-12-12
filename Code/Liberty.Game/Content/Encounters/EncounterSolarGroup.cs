using System.Collections.Generic;

namespace Liberty.Game.Content.Encounters;

public class EncounterSolarGroup : MissionSolar
{
    public EncounterSolarGroup()
    {
        Attitude = EncounterGroup.NoAttitude;
        Solar = null;
        Kind = -1;
        System = 0;
        Flags = EncounterObjectFlags.Invincible;
        HitPoints = -1;
    }

    public float Attitude;
    public KillableSolar? Solar;
    public int Kind;
    public new uint System;
    public EncounterObjectFlags Flags;
    public int HitPoints;
    public List<EncounterObjectPart> Parts = new();
}
