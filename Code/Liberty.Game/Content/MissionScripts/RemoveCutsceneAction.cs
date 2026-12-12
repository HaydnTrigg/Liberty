namespace Liberty.Game.Content.MissionScripts;

public class RemoveCutsceneAction : TriggerAction
{
    public string Rtc { get; set => field = NameLimits.Cut(value, NameLimits.FileName); } = "";

    public RemoveCutsceneAction(MissionBase? mission) : base(mission)
    {
        Rtc = "";
    }

    public override void Read(IniFileReader ini)
    {
        Rtc = ini.GetValueString(0);
    }

    public override void Execute()
    {
        Mission.EndRtc(Rtc);
    }
}
