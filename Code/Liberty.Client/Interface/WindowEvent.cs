namespace Liberty.Client.Interface;

public class WindowEvent
{
    public int Key;

    public int Type;

    public const int Released = 1;
    public const int Pressed = 2;
    public const int DoubleClicked = 3;
}
