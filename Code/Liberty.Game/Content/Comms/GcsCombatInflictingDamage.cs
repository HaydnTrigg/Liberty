using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatInflictingDamage : GcsLine
{
    public GcsCombatInflictingDamage(SystemInfo system, ObjectId sender, ObjectId receiver, float health) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel1))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 1);
        AddLine(GcsLineParts.GetLineVariant(health < 0.33 ? "gcs_combat_inflicting_damage_worst" : "gcs_combat_inflicting_damage", "-",
            Voice));
    }
}
