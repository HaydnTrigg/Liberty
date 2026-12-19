using System;
using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class GiveObjectiveListAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public IdString List = new();

    public GiveObjectiveListAction(MissionBase mission) : base(mission)
    {
        Ship = "";
    }

    public override void Read(IniReader ini)
    {
        Ship = ini.GetString(0);
        List.Id = NicknameId.Create(ini.GetString(1));
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return;
        }

        NpcDirectives? npc = Mission.FindShip(Ship);
        if (npc == null && string.Equals(PlayerShip.ScriptNickname, Ship, StringComparison.OrdinalIgnoreCase))
        {
            npc = Mission.RequiredOwnerPlayer.Ship;
        }
        if (npc == null)
        {
            return;
        }

        if (!Mission.ObjectLists.TryGetValue(List.Id, out DirectiveList? directives))
        {
            return;
        }

        if (npc.GetId() != Mission.RequiredOwnerPlayer.GetShipId())
        {
            ((NpcShip)npc).SetBehavior(null, true, false);
        }

        npc.SetDirectives(directives, ShipAi.DirectivePriority.HoldFire);
    }
}
