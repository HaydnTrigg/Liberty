namespace Liberty.Client.Interface;

public class KeyMapState
{
    public VirtualKey Key;

    public KeyModifiers Modifiers;

    public bool FromKeyboard;

    public char Character;

    public bool Down;

    public bool Repeat;

    public bool DoubleClick;

    public void CopyFrom(KeyMapState other)
    {
        Key = other.Key;
        Modifiers = other.Modifiers;
        FromKeyboard = other.FromKeyboard;
        Character = other.Character;
        Down = other.Down;
        Repeat = other.Repeat;
        DoubleClick = other.DoubleClick;
    }

    public void Zero()
    {
        Key = VirtualKey.None;
        Modifiers = default;
        FromKeyboard = false;
        Character = '\0';
        Down = false;
        Repeat = false;
        DoubleClick = false;
    }
}
