using Liberty.Game.Server.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class ForceLandAction : TriggerAction
{
    public BaseId Base;

    public ForceLandAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        string name = NameLimits.Cut(ini.GetString(0), NameLimits.ShortName);
        GameApi.GetBaseId(ref Base, name);
    }

    public override void Execute()
    {
        Player.ForceLand(Mission.OwnerClient, Base);
    }
}
