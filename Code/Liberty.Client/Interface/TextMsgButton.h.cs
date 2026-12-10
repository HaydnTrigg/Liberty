global using static Liberty.Client.TextMsgButton_h;

namespace Liberty.Client;

public partial class TextMsgButton : TextWin
{
    public TextMsgButton()
    {
        message = 0;
        enabled = true;
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (@event!.type == WINEVENT_PRESSED && enabled && @event.key == -1 && parent != null)
        {
            return parent.handle_command(TEXTMSGBUTTON_CLICKED, message, 0);
        }
        return false;
    }

    public override void on_mouse_enter(in Vector mouse)
    {
        if (enabled)
        {
            InterfaceSound_PlayRollover();
        }
    }

    public int message;
}

public static partial class TextMsgButton_h
{
    public const int TEXTMSGBUTTON_CLICKED = 0x3004;
    public const int TEXTMSGBUTTON_BACK = 0x300C;
    public const int TEXTMSGBUTTON_NEXT = 0x300D;
}
