using Liberty.Game.Common.Ai;

namespace Liberty.Game.Common;

public class SystemManager
{
    public void SetManeuversEnabled(bool enabled)
    {
        ((PilotState)this).Weapons.Enabled = enabled;
    }

    public TargetManager GetTargetManager()
    {
        return ((PilotState)this).Targets;
    }
}
