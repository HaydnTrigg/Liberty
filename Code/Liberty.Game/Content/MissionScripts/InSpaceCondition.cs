using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class InSpaceCondition : TriggerCondition
{
    public InSpaceCondition(MissionBase? mission) : base(mission)
    {
        InSpace = true;
    }

    public bool InSpace;

    public override void Read(IniFileReader ini)
    {
        InSpace = ini.GetValueBool(0);
    }

    public override bool Test(int @event, object? data)
    {
        return ContentPlayer.Find(Mission.OwnerClient) != null && (Mission.OwnerPlayer.Ship != null) == InSpace;
    }
}
