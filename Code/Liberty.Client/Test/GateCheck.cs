using System.Globalization;
using Liberty.Client.Flight;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Test;

internal static class GateCheck
{
    private const float MaxOffAxis = 100.0f;

    private static bool s_checked;

    internal static void Update()
    {
        ClientGameObject? player = Space.GetPlayer();
        Ship? ship = player != null ? Ship.Cast(player.Link.CommonObject) : null;
        if (player == null || ship == null || !ship.ControlExclusion.Player)
        {
            s_checked = false;
            return;
        }
        BehaviorManager? behavior = ship.GetBehaviorInterface();
        if (s_checked || behavior?.CurrentBehavior != BehaviorType.Dock ||
            behavior.Dock.DockTargetType != ObjectType.JumpGate || behavior.Dock.Target.Get() is not SpaceObject gate)
        {
            return;
        }
        s_checked = true;
        Vector from = player.GetPosition() - gate.GetPosition();
        Vector axis = gate.GetOrientation().GetK();
        float off = (from - axis * Vector.Dot(from, axis)).Magnitude();
        string text = string.Create(CultureInfo.InvariantCulture, $"jumping through a gate {off:F0} m off its axis");
        TestDriver.Report(text);
        if (off > MaxOffAxis)
        {
            TestDriver.Finish(false, text);
        }
    }
}
