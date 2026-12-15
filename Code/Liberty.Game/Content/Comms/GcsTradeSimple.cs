using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsTradeSimple : GcsLine
{
    public GcsTradeSimple(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        GcsLineParts.AddSingleLine(this, VoiceFlags.Fidget, "gcs_fidget_trade_simple");
    }
}
