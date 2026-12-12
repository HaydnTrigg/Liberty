using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class EncounterLaunchedCondition : TriggerCondition
{
    public EncounterLaunchedCondition(MissionBase? mission) : base(mission)
    {
    }

    public IdString Encounter = new();

    public override void Read(IniFileReader ini)
    {
        Encounter.Id = NicknameId.Create(ini.GetValueString(0));
    }

    public override bool Test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        foreach (uint launched in (List<uint>)data)
        {
            if (launched == Encounter.Id)
            {
                return true;
            }
        }
        return false;
    }
}
