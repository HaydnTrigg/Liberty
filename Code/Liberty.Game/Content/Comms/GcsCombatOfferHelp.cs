using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatOfferHelp : GcsLine
{
    public GcsCombatOfferHelp(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Sender);
        NpcDirectives? other = system.FindShip(Receiver);
        if (npc == null || other == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel2))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 9);
        Lines.Add(GameApi.GetNicknameId("gcs_misc_thisis+"));
        AddLine(GcsLineParts.GetFactionLine(npc));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, npc, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, npc, null));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_to"));
        AddLine(GcsLineParts.GetFactionLine(other));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, other, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, other, "-"));
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_offerhelp", "-", Voice));
    }
}
