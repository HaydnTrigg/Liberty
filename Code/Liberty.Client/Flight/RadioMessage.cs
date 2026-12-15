namespace Liberty.Client.Flight;

public class RadioMessage
{
    internal const int MaxLines = 16;

    public RadioMessage()
    {
        LineCount = 1;
        Type = StringId.None;
        RadioSilence = 0.0f;
    }

    public ObjectId Sender;
    public ObjectId Receiver;
    public Costume Costume = new();
    public uint Voice;
    public StringId Name;
    public uint[] Lines = new uint[MaxLines];
    public int LineCount;
    public StringId Type;
    public float Volume;
    public float RadioSilence;
    public CommResult Result;

    public void CopyFrom(RadioMessage other)
    {
        Sender = other.Sender;
        Receiver = other.Receiver;
        Costume = other.Costume;
        Voice = other.Voice;
        Name = other.Name;
        global::System.Array.Copy(other.Lines, Lines, MaxLines);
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
