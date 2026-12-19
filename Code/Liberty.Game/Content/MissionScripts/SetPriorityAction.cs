using System;
using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetPriorityAction : TriggerAction
{
    public IdString Label = new();

    public ShipAi.DirectivePriority Priority;

    public SetPriorityAction(MissionBase mission) : base(mission)
    {
        Priority = ShipAi.DirectivePriority.HoldFire;
    }

    public override void Read(IniReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetString(0));

        if (string.Equals(ini.GetString(1), "NORMAL", StringComparison.OrdinalIgnoreCase))
        {
            Priority = ShipAi.DirectivePriority.MayFight;
        }
        else if (string.Equals(ini.GetString(1), "ALWAYS_EXECUTE", StringComparison.OrdinalIgnoreCase))
        {
            Priority = ShipAi.DirectivePriority.HoldFire;
        }
    }

    public override void Execute()
    {
        for (LinkedListNode<ObjectId>? node = Mission.LabelObjects.First(Label.Id); node != null; node = node.Next)
        {
            NpcShip? npc = Mission.FindShip(node.Value);
            if (npc != null)
            {
                npc.SetPriority(Priority);
            }
        }
    }
}
