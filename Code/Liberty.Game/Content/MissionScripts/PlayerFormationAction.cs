using System;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;

namespace Liberty.Game.Content.MissionScripts;

public class PlayerFormationAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Formation? Formation;

    private Formation RequiredFormation => Formation ?? throw new InvalidOperationException("The action has no formation.");

    public PlayerFormationAction(MissionBase mission) : base(mission)
    {
        Ship = "";
    }

    public override void Read(IniFileReader ini)
    {
        Formation = Formation.Find(NicknameId.Create(ini.GetValueString(0)));
        Ship = ini.GetValueString(1);
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            NpcGroups.FormShips([Mission.OwnerShip, Mission.RequireShip(Ship)], RequiredFormation, false);
        }
    }
}
