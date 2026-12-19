using System;
using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class InTradelaneCondition : TriggerCondition
{
    public InTradelaneCondition(MissionBase mission) : base(mission)
    {
        InLane = true;
    }

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public bool InLane;

    public override void Read(IniReader ini)
    {
        InLane = ini.GetBool(0);
        Object = ini.GetString(1);
    }

    public override bool Test(ControllerMessage? message)
    {
        if (ContentPlayer.Find(Mission.OwnerClient) == null || Mission.RequiredOwnerPlayer.Ship == null)
        {
            return false;
        }

        NpcDirectives? ship;

        if (string.Equals(PlayerShip.ScriptNickname, Object, StringComparison.OrdinalIgnoreCase))
        {
            ship = Mission.RequiredOwnerPlayer.Ship;
        }
        else
        {
            ship = Mission.FindShip(Object);
        }

        return ship != null && ship.InTradeLane() == InLane;
    }
}
