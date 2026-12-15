using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockHailAnswer : GcsLine
{
    public GcsDockHailAnswer(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Sender);
        if (npc == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.HailHailee))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 5);
        Lines.Add(GameApi.GetNicknameId("gcs_misc_thisis+"));
        AddLine(GcsLineParts.GetFactionLine(npc));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, npc, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, npc, "-"));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockhail_hailee_datasubmit", "-", Voice));
    }
}
