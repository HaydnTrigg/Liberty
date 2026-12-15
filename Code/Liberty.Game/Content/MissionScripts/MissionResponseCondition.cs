using System;

namespace Liberty.Game.Content.MissionScripts;

public class MissionResponseCondition : TriggerCondition
{
    public MissionResponseCondition(MissionBase mission) : base(mission)
    {
        ExpectsAccept = true;
    }

    public bool ExpectsAccept;

    public override void Read(IniFileReader ini)
    {
        if (string.Equals(ini.GetValueString(0), "accept", StringComparison.OrdinalIgnoreCase))
        {
            ExpectsAccept = true;
        }
        else if (string.Equals(ini.GetValueString(0), "reject", StringComparison.OrdinalIgnoreCase))
        {
            ExpectsAccept = false;
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is MissionResponseMessage response && response.Accepted == ExpectsAccept;
    }
}
