using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatTakingDamage : GcsLine
{
    public GcsCombatTakingDamage(SystemInfo system, ObjectId sender, ObjectId receiver, float health) : base(system, sender, receiver)
    {
        if (!GcsLine.UseCombatVoice(this))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 1);
        AddLine(GcsLineParts.GetLineVariant(health < 0.49 ? "gcs_combat_taking_damage_worst" : "gcs_combat_taking_damage", "-", Voice));
    }
}
