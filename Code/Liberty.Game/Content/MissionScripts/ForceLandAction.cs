using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class ForceLandAction : TriggerAction
{
    public BaseId Base;

    public ForceLandAction(MissionBase mission) : base(mission)
    {
        Base = BaseId.None;
    }

    public override void Read(IniFileReader ini)
    {
        string name = NameLimits.Cut(ini.GetValueString(0), NameLimits.ShortName);
        GameApi.GetBaseId(ref Base, name);
    }

    public override void Execute()
    {
        Player.ForceLand(Mission.OwnerClient, Base);
    }
}
