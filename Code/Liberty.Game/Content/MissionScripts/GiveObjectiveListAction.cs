using System;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class GiveObjectiveListAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public IdString List = new();

    public GiveObjectiveListAction(MissionBase? mission) : base(mission)
    {
        Ship = "";
    }

    public override void Read(IniFileReader ini)
    {
        Ship = ini.GetValueString(0);
        List.Id = NicknameId.Create(ini.GetValueString(1));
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
            npc = Mission.OwnerPlayer.Ship;
        }
        if (npc == null)
        {
            return;
        }

        bool found = Mission.ObjectLists.TryGetValue(List.Id, out DirectiveList? directives);
        if (!found)
        {
            return;
        }

        if (npc.GetId() != Mission.OwnerPlayer.GetShipId())
        {
            ((NpcShip)npc).SetBehavior(null, true, false);
        }

        npc.SetDirectives(directives, (ShipAi.DirectivePriority)0);
    }
}
