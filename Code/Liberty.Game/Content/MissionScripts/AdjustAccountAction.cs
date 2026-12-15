using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class AdjustAccountAction : TriggerAction
{
    public int Amount;

    public AdjustAccountAction(MissionBase mission) : base(mission)
    {
        Amount = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Amount = ini.GetValueInt(0);
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            Mission.RequiredOwnerPlayer.AdjustCash(Amount);
        }
    }
}
