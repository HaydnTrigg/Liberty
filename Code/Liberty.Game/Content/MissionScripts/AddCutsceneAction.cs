using System;

namespace Liberty.Game.Content.MissionScripts;

public class AddCutsceneAction : TriggerAction
{
    public string File { get; set => field = NameLimits.Cut(value, NameLimits.FileName); } = "";

    public bool Repeatable;

    public AddCutsceneAction(MissionBase? mission) : base(mission)
    {
        File = "";
        Repeatable = false;
    }

    public override void Read(IniFileReader ini)
    {
        File = ini.GetValueString(0);
        if (!ini.IsValueEmpty(1) && string.Equals(ini.GetValueString(1), "repeatable", StringComparison.OrdinalIgnoreCase))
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
