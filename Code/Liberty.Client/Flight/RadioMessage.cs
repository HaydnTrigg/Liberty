namespace Liberty.Client.Flight;

public class RadioMessage
{
    public RadioMessage()
    {
        LineCount = 1;
        Type = 0;
        RadioSilence = 0.0f;
    }

    public uint Sender;
    public uint Receiver;
    public Costume Costume = new();
    public uint Voice;
    public uint Name;
    public uint[] Lines = new uint[16];
    public int LineCount;
    public uint Type;
    public float Volume;
    public float RadioSilence;
    public uint Result;

    public void CopyFrom(RadioMessage other)
    {
        Sender = other.Sender;
        Receiver = other.Receiver;
        Costume = other.Costume;
        Voice = other.Voice;
        Name = other.Name;
        global::System.Array.Copy(other.Lines, Lines, 16);
        LineCount = other.LineCount;
        Type = other.Type;
        Volume = other.Volume;
        RadioSilence = other.RadioSilence;
        Result = other.Result;
    }

    public bool FromPlayer()
    {
        ClientGameObject? player = Space.GetPlayer();
        return player != null && player.GetId() == Sender;
    }

    public bool ToPlayer()
    {
        ClientGameObject? player = Space.GetPlayer();
        return player != null && player.GetId() == Receiver;
    }
}
