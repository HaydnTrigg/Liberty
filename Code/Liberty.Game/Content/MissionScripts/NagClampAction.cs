using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class NagClampAction : TriggerAction
{
    public bool Clamp;

    public NagClampAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Clamp = ini.GetBool(0);
    }

    public override void Execute()
    {
        foreach (NpcShip ship in Mission.NpcShips.Values)
        {
            ship.SetQuiet(Clamp);
        }
        Mission.Nags.Quiet = Clamp;
    }
}
