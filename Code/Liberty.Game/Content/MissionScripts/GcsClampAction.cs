using Liberty.Game.Content.Comms;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class GcsClampAction : TriggerAction
{
    public bool Clamp;

    public GcsClampAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Clamp = ini.GetBool(0);
    }

    public override void Execute()
    {
        GcsSettings.SetDisabled(Clamp);
    }
}
