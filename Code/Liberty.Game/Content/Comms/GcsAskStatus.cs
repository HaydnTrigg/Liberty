using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsAskStatus : GcsLine
{
    public GcsAskStatus(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Sender);
        if (npc == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.Fidget))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 8);
        AddLine(GcsLineParts.GetLineVariant("gcs_misc_attentionallwingmen", "+", Voice));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_thisis+"));
        AddLine(GcsLineParts.GetFactionLine(npc));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, npc, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, npc, null));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_dash"));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Number, npc, null));
        AddLine(GcsLineParts.GetLineVariant("gcs_fidget_whatstatus", "-", Voice));
    }
}
