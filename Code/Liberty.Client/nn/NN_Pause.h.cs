global using static Liberty.Client.NN_Pause_h;

namespace Liberty.Client;

public partial class NN_Pause : WinControl, Event.Handler
{
    public int find_button(MsgArg button)
    {
        for (int i = 0; i < 5; i++)
        {
            if (button == MsgArg.Of(buttons[i]))
            {
                return i;
            }
        }
        return -1;
    }

    public bool mouseShown;
    public bool closing;
    public TextControl? title;
    public WireButtonControl?[] buttons = new WireButtonControl?[5];
    public TextControl?[] buttonTexts = new TextControl?[5];
    public int[] actions = new int[5];
}

public static partial class NN_Pause_h
{
    public const int PAUSE_CLOSE = 0;
    public const int PAUSE_RESUME = 1;
    public const int PAUSE_SAVE = 2;
    public const int PAUSE_LOAD = 3;
    public const int PAUSE_OPTIONS = 4;
    public const int PAUSE_QUIT = 5;
    public const int PAUSE_MP6 = 6;
    public const int PAUSE_MP7 = 7;
}
