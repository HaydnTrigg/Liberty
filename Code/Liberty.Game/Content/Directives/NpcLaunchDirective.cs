using System;
using Liberty.Game.Content.Docking;
using Liberty.Files.Ini;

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

    public override void Read(IniReader ini)
    {
        Operation.Target = ObjectId.FromNickname(ini.GetString(0));
        Operation.Index = ini.GetInt(1);

        string typeName = ini.GetString(2);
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
