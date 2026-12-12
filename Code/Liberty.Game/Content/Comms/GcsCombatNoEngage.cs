using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatNoEngage : GcsLine
{
    public GcsCombatNoEngage(SystemInfo? system, uint sender, uint receiver, int reason) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 2);
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_order_noengage", "-", Voice));
        Lines.Add(GameApi.GetNicknameId(reason == 2 ? "gcs_combat_noengagereason_tootough_01-" :
            "gcs_combat_noengagereason_toofar_01-"));
    }
}
