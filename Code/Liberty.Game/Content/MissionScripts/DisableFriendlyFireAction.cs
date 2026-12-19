using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class DisableFriendlyFireAction : TriggerAction
{
    public List<string> Names = new();

    public DisableFriendlyFireAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        for (uint valueIndex = 0; !ini.IsEmpty(valueIndex); valueIndex++)
        {
            Names.Add(NameLimits.Cut(ini.GetString(valueIndex), NameLimits.Nickname));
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
