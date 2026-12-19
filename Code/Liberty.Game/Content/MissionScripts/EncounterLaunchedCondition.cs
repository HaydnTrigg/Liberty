using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class EncounterLaunchedCondition : TriggerCondition
{
    public EncounterLaunchedCondition(MissionBase mission) : base(mission)
    {
    }

    public IdString Encounter = new();

    public override void Read(IniReader ini)
    {
        Encounter.Id = NicknameId.Create(ini.GetString(0));
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not EncounterLaunchedMessage encounter)
        {
            return false;
        }

        foreach (uint launched in encounter.Wings)
        {
            if (launched == Encounter.Id)
            {
                return true;
            }
        }
        return false;
    }
}
