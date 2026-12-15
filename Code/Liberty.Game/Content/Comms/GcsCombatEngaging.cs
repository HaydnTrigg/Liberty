using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatEngaging : GcsLine
{
    public GcsCombatEngaging(SystemInfo system, ObjectId sender, ObjectId targetId) : base(system, sender, ObjectId.None)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            return;
        }

        NpcDirectives? target = system.FindShip(targetId);
        if (target == null)
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 4);
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_engaging", "+", Voice));
        AddLine(GcsLineParts.GetFactionLine(target));
        if (Lines[^1] == 0)
        {
            System = null;
            return;
        }

        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, target, null));
        if (Lines[^1] == 0)
        {
            System = null;
            return;
        }

        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, target, "-"));
        if (Lines[^1] == 0)
        {
            System = null;
        }
    }
}
