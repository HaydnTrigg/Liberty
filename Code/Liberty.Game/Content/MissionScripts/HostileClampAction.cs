namespace Liberty.Game.Content.MissionScripts;

public class HostileClampAction : TriggerAction
{
    public bool Clamp;

    public HostileClampAction(MissionBase? mission) : base(mission)
    {
        Clamp = true;
    }

    public override void Read(IniFileReader ini)
    {
        Clamp = !ini.GetValueBool(0);
    }

    public override void Execute()
    {
        SpacePop.SetHostileClamp(Clamp);
    }
}
