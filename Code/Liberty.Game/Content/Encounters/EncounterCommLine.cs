using Liberty.Game.Content.Comms;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class EncounterCommLine : GcsPlayerLine
{
    public uint GetVoice()
    {
        if (Voice == 0)
        {
            SpaceObjects.GetVoiceId(Sender, ref Voice);
        }
        return Voice;
    }

    public int Speaker;
    public int Audience;
    public string Line = "";
    public bool Ready;

    public new EncounterCommLine Clone()
    {
        EncounterCommLine copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterCommLine other)
    {
        base.CopyFrom(other);
        Speaker = other.Speaker;
        Audience = other.Audience;
        Line = other.Line;
        Ready = other.Ready;
    }

    public EncounterCommLine() : base(null)
    {
        Speaker = 0;
        Audience = 0;
        Ready = false;
    }

    public override GcsCopyableLine? CloneLine()
    {
        return Clone();
    }

    public override bool CanSend()
    {
        return base.CanSend() && Ready;
    }
}
