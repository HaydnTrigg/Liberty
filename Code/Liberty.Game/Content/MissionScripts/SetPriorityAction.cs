using System;
using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class SetPriorityAction : TriggerAction
{
    public IdString Label = new();

    public ShipAi.DirectivePriority Priority;

    public SetPriorityAction(MissionBase mission) : base(mission)
    {
        Priority = ShipAi.DirectivePriority.HoldFire;
    }

    public override void Read(IniFileReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetValueString(0));

        if (string.Equals(ini.GetValueString(1), "NORMAL", StringComparison.OrdinalIgnoreCase))
        {
            Priority = ShipAi.DirectivePriority.MayFight;
        }
        else if (string.Equals(ini.GetValueString(1), "ALWAYS_EXECUTE", StringComparison.OrdinalIgnoreCase))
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
