using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class Maneuver
{
    public string Nickname = "";
    public string IconName = "";

    public string LitIconName = "";

    public int ToolTipId;

    public int KeyEvent;

    public int Behavior;
    public ButtonIcon? Icon;
    public ButtonIcon? LitIcon;
}
