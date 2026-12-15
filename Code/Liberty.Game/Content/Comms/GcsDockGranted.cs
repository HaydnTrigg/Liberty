using System.Collections.Generic;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockGranted : GcsLine
{
    public GcsDockGranted(SystemInfo system, ObjectId sender, ObjectId receiver, TerminalType dockType, int dockIndex) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.DockRequestDock))
        {
            return;
        }

        if (dockType == TerminalType.Ring)
        {
            GcsLineParts.BeginLine(this, 6);
            AddLine(GcsLineParts.GetLineVariant("gcs_misc_ack", "-", Voice));
            Lines.Add(GameApi.GetNicknameId("gcs_dockrequest_yourrequest+"));
            Lines.Add(GameApi.GetNicknameId("gcs_dockrequest_toland"));
            AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_granted", "-", Voice));
            AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_proceed", "+", Voice));
            Lines.Add(GameApi.GetNicknameId("gcs_dockrequest_toland-"));
            return;
        }

        GcsLineParts.BeginLine(this, dockIndex <= 20 ? 7 : 8);
        AddLine(GcsLineParts.GetLineVariant("gcs_misc_ack", "-", Voice));
        Lines.Add(GameApi.GetNicknameId("gcs_dockrequest_yourrequest+"));
        AddLine(GcsLineParts.DockTypeLine(dockType, ""));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_granted", "-", Voice));
        AddLine(GcsLineParts.GetLineVariant("gcs_dockrequest_proceed", "+", Voice));
        AddLine(GcsLineParts.DockTypeLine(dockType, "_number"));

        if (dockIndex <= 20)
        {
            AddLine(GcsLineParts.NumberText(dockIndex + 1, "-"));
        }
        else
        {
            List<string> digits = GcsLineParts.GetNumberLines(dockIndex + 1, "-");
            AddLine(digits[0]);
            AddLine(digits[1]);
        }
    }
}
