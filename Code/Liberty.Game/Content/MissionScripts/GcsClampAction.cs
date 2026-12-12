using Liberty.Game.Content.Comms;

namespace Liberty.Game.Content.MissionScripts;

public class GcsClampAction : TriggerAction
{
    public bool Clamp;

    public GcsClampAction(MissionBase? mission) : base(mission)
    {
        Clamp = false;
    }

    public override void Read(IniFileReader ini)
    {
        Clamp = ini.GetValueBool(0);
    }

    public override void Execute()
    {
        GcsSettings.SetDisabled(Clamp);
    }
}
