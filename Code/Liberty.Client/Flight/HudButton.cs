using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class HudButton : WindowButton, IHudItem
{
    public HudButton(IniFileReader ini)
    {
        ActionEvent = UserCommand.None;
        Transform.Translation = new Vector(0.0f, 0.0f, -5.0f);
        while (ini.ReadValue())
        {
            if (ini.IsValue("action"))
                SetAction(ini.GetValueString());
            else if (ini.IsValue("object"))
                Create(null, ini.GetValueString(), null);
            else if (ini.IsValue("object_pos"))
            {
                Vector position = ini.GetVector();
                Transform.Translation = position;
                Base.Translation = position;
                SetTransform(Base);
            }
            else if (ini.IsValue("tool_tip_id"))
                ItemState.ToolTipIds = (StringId)FloatToInt(ini.GetValueFloat(0));
        }
    }

    protected override void Destruct()
    {
        base.OnClose();
        ItemState.Delete();
        base.Destruct();
    }

    public void SetAction(string? value)
    {
        Action = value ?? "";
        ActionEvent = UserCommand.None;
        if (Action == "radio")
            ActionEvent = UserCommand.Radio;
        else if (Action == "status")
            ActionEvent = UserCommand.Status;
        else if (Action == "zoom")
            ActionEvent = UserCommand.RadarZoom;
        else if (Action == "navmap")
            ActionEvent = UserCommand.NavMap;
        else if (Action == "toggle_manuevers")
            ActionEvent = UserCommand.ManeuverWindow;
    }

    public override void Draw()
    {
        OpenGl.Disable(GlCapability.DepthTest);
        base.Draw();
    }

    public override void Update()
    {
        Visible = Hud.s_buttonsShown && ClientConfig.IsOptionOn(ConfigOption.Interface) && ClientConfig.IsOptionOn(ConfigOption.Hud);
        if (MouseOver)
            ((IHudItem)this).RequestToolTip();
        base.Update();
    }

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (mouseEvent.Key == KeyMap.KeyButton0 && mouseEvent.Type == WindowEventType.Pressed)
        {
            ShipKeyCommand command = new ShipKeyCommand();
            command.Event = ActionEvent;
            if (command.Event != UserCommand.None)
                return Space.HandleKeyCommand(command);
        }
        return false;
    }

    public string Action = "";

    public UserCommand ActionEvent;

    public HudItemState ItemState { get; } = new();
}
