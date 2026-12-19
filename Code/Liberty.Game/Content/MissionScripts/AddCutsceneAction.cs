using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class AddCutsceneAction : TriggerAction
{
    public string File { get; set => field = NameLimits.Cut(value, NameLimits.FileName); } = "";

    public bool Repeatable;

    public AddCutsceneAction(MissionBase mission) : base(mission)
    {
        File = "";
        Repeatable = false;
    }

    public override void Read(IniReader ini)
    {
        File = ini.GetString(0);
        if (!ini.IsEmpty(1) && string.Equals(ini.GetString(1), "repeatable", StringComparison.OrdinalIgnoreCase))
        {
            Repeatable = true;
        }
    }

    public override void Execute()
    {
        MissionRtc rtc = new();
        rtc.File = File;
        rtc.Repeatable = Repeatable;
        Mission.StartRtc(rtc);
        Mission.Rtcs.Add(rtc);
    }
}
