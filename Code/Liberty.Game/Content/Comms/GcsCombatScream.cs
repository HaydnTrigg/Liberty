using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatScream : GcsLine
{
    public GcsCombatScream(SystemInfo? system, uint sender, uint receiver) : base(system, sender, receiver)
    {
        if (!GcsLine.UseCombatVoice(this))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 1);
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_scream", "-", Voice));
    }
}
