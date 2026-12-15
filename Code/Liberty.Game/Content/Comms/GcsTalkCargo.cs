using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsTalkCargo : GcsLine
{
    public GcsTalkCargo(SystemInfo system, ObjectId sender, ObjectId receiver, GoodId good) : base(system, sender, receiver)
    {
        if (!GcsLineParts.UseSenderVoice(this, VoiceFlags.Fidget))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 3);
        AddLine(GcsLineParts.GetLineVariant("gcs_fidget_trade_ihear", "+", Voice));
        AddLine(GcsLineParts.GetGoodLine(good));
        AddLine(GcsLineParts.GetLineVariant("gcs_fidget_talkcargo", "-", Voice));
    }
}
