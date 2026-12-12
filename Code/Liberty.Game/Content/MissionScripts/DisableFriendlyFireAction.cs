using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class DisableFriendlyFireAction : TriggerAction
{
    public List<string> Names = new();

    public DisableFriendlyFireAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
        {
            Names.Add(NameLimits.Cut(ini.GetValueString(valueIndex), NameLimits.Nickname));
        }
    }

    public override void Execute()
    {
        List<string> excused = Mission.FriendlyFireExcused;
        foreach (string name in Names)
        {
            if (!excused.Contains(name))
            {
                excused.Add(name);
            }
        }
    }
}
