using Liberty.Client.Interface;

using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class Maneuver
{
    public string Nickname = "";
    public string IconName = "";

    public string LitIconName = "";

    public StringId ToolTipId;

    public UserCommand KeyEvent;

    public BehaviorType Behavior;
    public ButtonIcon? Icon;
    public ButtonIcon? LitIcon;
}
