
namespace Liberty.Client;

public partial class RadioMessage : IClone<RadioMessage>
{
    public RadioMessage()
    {
        lineCount = 1;
        type = 0;
        radioSilence = 0.0f;
    }

    public uint sender;
    public uint receiver;
    public Costume costume = new();
    public uint voice;
    public uint name;
    public uint[] lines = new uint[16];
    public int lineCount;
    public uint type;
    public float volume;
    public float radioSilence;
    public uint result;

    public RadioMessage Clone()
    {
        RadioMessage copy = new RadioMessage();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(RadioMessage other)
    {
        sender = other.sender;
        receiver = other.receiver;
        costume = other.costume;
        voice = other.voice;
        name = other.name;
        global::System.Array.Copy(other.lines, lines, 16);
        lineCount = other.lineCount;
        type = other.type;
        volume = other.volume;
        radioSilence = other.radioSilence;
        result = other.result;
    }
}

public partial class RadioInbox
{
    public RadioInbox()
    {
        count = 0;
    }

    public void push(RadioMessage message)
    {
        if (count < 16)
        {
            messages[count++].CopyFrom(message);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/space/radio.h", 58,
                "inbox overflow - too many comm messages");
        }
    }

    public uint count;
    public RadioMessage[] messages = Arrays.New<RadioMessage>(16);
}

public static partial class Globals
{
    public static RadioInbox radioInboxPlayer = new();
    public static RadioInbox radioInboxOther = new();
}
