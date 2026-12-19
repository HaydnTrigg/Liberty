using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class InSpaceCondition : TriggerCondition
{
    public InSpaceCondition(MissionBase mission) : base(mission)
    {
        InSpace = true;
    }

    public bool InSpace;

    public override void Read(IniReader ini)
    {
        InSpace = ini.GetBool(0);
    }

    public override bool Test(ControllerMessage? message)
    {
        return ContentPlayer.Find(Mission.OwnerClient) != null && (Mission.RequiredOwnerPlayer.Ship != null) == InSpace;
    }
}
