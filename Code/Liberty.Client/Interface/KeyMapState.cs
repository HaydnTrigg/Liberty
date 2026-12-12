namespace Liberty.Client.Interface;

public class KeyMapState
{
    public int Key;

    public KeyModifiers Modifiers;

    public uint Message;

    public long MessageParameter;

    public bool Down;

    public bool Repeat;

    public bool DoubleClick;

    public void CopyFrom(KeyMapState other)
    {
        Key = other.Key;
        Modifiers = other.Modifiers;
        Message = other.Message;
        MessageParameter = other.MessageParameter;
        Down = other.Down;
        Repeat = other.Repeat;
        DoubleClick = other.DoubleClick;
    }

    public void Zero()
    {
        Key = 0;
        Modifiers = KeyModifiers.None;
        Message = 0;
        MessageParameter = 0;
        Down = false;
        Repeat = false;
        DoubleClick = false;
    }
}
