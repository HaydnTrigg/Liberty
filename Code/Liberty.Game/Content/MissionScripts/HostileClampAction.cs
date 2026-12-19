using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class HostileClampAction : TriggerAction
{
    public bool Clamp;

    public HostileClampAction(MissionBase mission) : base(mission)
    {
        Clamp = true;
    }

    public override void Read(IniReader ini)
    {
        Clamp = !ini.GetBool(0);
    }

    public override void Execute()
    {
        SpacePop.SetHostileClamp(Clamp);
    }
}
