namespace Liberty.Client.Interface;

[global::System.Flags]
public enum KeyCommandStates
{
    None = 0,
    KeyDown = 1,
    KeyUp = 2,
    Repeat = 4,

    ShiftIgnore = 8,
}
