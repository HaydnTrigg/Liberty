using System;
using Liberty.Game.Content.Docking;

namespace Liberty.Game.Content.Directives;

public class NpcLaunchDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.Launch;
    }

    public ShipAi.LaunchDirective Operation = new();

    public override bool Execute(NpcDirectives npc)
    {
        if (Operation.Index == -1 || Operation.Target == ObjectId.None)
        {
            uint dockPointIndex = (uint)Operation.Index;
            bool hasReservation = DockRequests.FindDockReservation(npc.GetId(), ref Operation.Target, ref dockPointIndex, ref Operation.Terminal);
            Operation.Index = (int)dockPointIndex;
            if (!hasReservation)
            {
                return false;
            }
        }

        NpcDirective.SetDefaultPriority(Operation, npc);
        WingDocking.SetShipLights(npc.GetId(), false);
        return npc.SubmitDirective(Operation);
    }

    public void SetTarget(ObjectId target, int dockPointIndex, TerminalType terminal)
    {
        Operation.Target = target;
        Operation.Index = dockPointIndex;
        Operation.Terminal = terminal;
    }

    public override void Read(IniFileReader ini)
    {
        Operation.Target = ObjectId.FromNickname(ini.GetValueString(0));
        Operation.Index = ini.GetValueInt(1);

        string typeName = ini.GetValueString(2);
        foreach (LaunchType launchType in NpcDirective.s_launchTypes)
        {
            if (string.Equals(typeName, launchType.Name, StringComparison.OrdinalIgnoreCase))
            {
                Operation.Terminal = launchType.Type;
                break;
            }
        }
    }
}
