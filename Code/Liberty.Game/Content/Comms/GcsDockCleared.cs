using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockCleared : GcsLine
{
    public GcsDockCleared(SystemInfo system, ObjectId sender, ObjectId receiver, TerminalType dockType) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Receiver);
        if (npc == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.DockRequestDock))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 7);
        AddLine(GcsLineParts.GetFactionLine(npc));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Designation, npc, null));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Wing, npc, null));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_dash"));
        AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Number, npc, null));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_nowcleared", "+", Voice));
        AddLine(GcsLineParts.DockTypeLine(dockType, "-"));
    }
}
