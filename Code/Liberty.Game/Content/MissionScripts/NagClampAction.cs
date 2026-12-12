namespace Liberty.Game.Content.MissionScripts;

public class NagClampAction : TriggerAction
{
    public bool Clamp;

    public NagClampAction(MissionBase? mission) : base(mission)
    {
        Clamp = false;
    }

    public override void Read(IniFileReader ini)
    {
        Clamp = ini.GetValueBool(0);
    }

    public override void Execute()
    {
        foreach (NpcShip? ship in Mission!.NpcShips.Values)
        {
            ship!.SetQuiet(Clamp);
        }
        Mission.Nags.Quiet = Clamp;
    }
}
