
namespace Liberty.Client;

public partial class NN_MainButton : WinControl, Event.Handler, ButtonMover, ButtonScaler
{
    public float open_scale(int index)
    {
        if (infoCard)
        {
            return 0.05f;
        }
        return closeScales[index];
    }

    public Vector open_position(int index)
    {
        if (infoCard)
        {
            return new Vector(0.0f, -0.075f, -1.25f);
        }
        return buttonPositions[index];
    }

    public void select_roots()
    {
        for (int i = 0; i < 7; i++)
        {
            if (roots[i] != null)
            {
                bool selected = buttons[i] == openWindow || buttons[i] == closingWindow;
                roots[i]!.handle_message(WIN_SET_SELECTED, selected, 0);
            }
        }
    }

    public ButtonControl? navMapButton;
    public ButtonControl? inventoryButton;
    public ButtonControl? missionLogButton;
    public ButtonControl? playerInfoButton;
    public ButtonControl? chatButton;
    public ButtonControl? groupButton;
    public ButtonControl? helpButton;
    public ButtonControl? navMapRoot;
    public ButtonControl? inventoryRoot;
    public ButtonControl? missionLogRoot;
    public ButtonControl? playerInfoRoot;
    public ButtonControl? chatRoot;
    public ButtonControl? groupRoot;
    public ButtonControl? helpRoot;
    public WinControl? openWindow;
    public int openId;
    public int openToolTip;
    public StaticControl? background;
    public WinControl?[] buttons = new WinControl?[7];
    public WinControl?[] roots = new WinControl?[7];
    public Vector[] buttonPositions = new Vector[7];
    public Vector[] windowPositions = new Vector[7];
    public float[] closeScales = new float[7];
    public Vector[] backgroundPositions = new Vector[7];
    public StaticControl? windowBackground;
    public WinControl? closingWindow;
    public uint closingId;
    public int closingToolTip;
    public Vector closingPosition;
    public WinControl? waitingWindow;
    public uint waitingId;
    public bool infoCard;
    public bool dealerOpen;
    public bool moving;
    public bool storyPending;

    public ButtonMover_State ButtonMover_state { get; } = new();

    public ButtonScaler_State ButtonScaler_state { get; } = new();
}

public static partial class Globals
{
    public static NN_MainButton? openMainButton;
}
