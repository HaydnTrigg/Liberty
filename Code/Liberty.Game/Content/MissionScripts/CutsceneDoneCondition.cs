using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class CutsceneDoneCondition : TriggerCondition
{
    public CutsceneDoneCondition(MissionBase mission) : base(mission)
    {
    }

    public string Rtc { get; set => field = NameLimits.Cut(value, NameLimits.FileName); } = "";

    public override void Read(IniReader ini)
    {
        Rtc = ini.GetString(0);
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not RtcDoneMessage done)
        {
            return false;
        }

        foreach (MissionRtc running in Mission.Rtcs)
        {
            if (running.Info != null && done.Scene == running.Info.Rtc &&
                string.Equals(running.File, Rtc, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
