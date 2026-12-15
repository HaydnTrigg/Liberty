using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server;

namespace Liberty.Game.Content.Comms;

public class GcsCombatNoEngage : GcsLine
{
    public GcsCombatNoEngage(SystemInfo system, ObjectId sender, ObjectId receiver, CombatState reason) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 2);
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_order_noengage", "-", Voice));
        Lines.Add(GameApi.GetNicknameId(reason == CombatState.TooHostile ? "gcs_combat_noengagereason_tootough_01-" :
            "gcs_combat_noengagereason_toofar_01-"));
    }
}
