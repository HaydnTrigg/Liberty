using System;
using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class SetPriorityAction : TriggerAction
{
    public IdString Label = new();

    public int Priority;

    public SetPriorityAction(MissionBase? mission) : base(mission)
    {
        Priority = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetValueString(0));

        if (string.Equals(ini.GetValueString(1), "NORMAL", StringComparison.OrdinalIgnoreCase))
        {
            Priority = 1;
        }
        else if (string.Equals(ini.GetValueString(1), "ALWAYS_EXECUTE", StringComparison.OrdinalIgnoreCase))
        {
            Priority = 0;
        }
    }

    public override void Execute()
    {
        for (LinkedListNode<uint>? node = Mission.LabelObjects.First(Label.Id); node != null; node = node.Next)
        {
            NpcShip? npc = Mission.FindShip(node.Value);
            if (npc != null)
            {
                npc.SetPriority((ShipAi.DirectivePriority)Priority);
            }
        }
    }
}
