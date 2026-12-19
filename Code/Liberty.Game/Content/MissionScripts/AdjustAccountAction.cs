using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class AdjustAccountAction : TriggerAction
{
    public int Amount;

    public AdjustAccountAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Amount = ini.GetInt(0);
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            Mission.RequiredOwnerPlayer.AdjustCash(Amount);
        }
    }
}
