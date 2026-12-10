
namespace Liberty.Client;
using static Liberty.Client.NN_Exit_cpp;

public partial class NN_Exit : WinControl, Event.Handler
{
    public NN_Exit()
    {
        mouseShown = false;
        text = null;
    }

    protected override void Destruct()
    {
        KeyMap_RemoveHandler(this);
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    public override void update()
    {
    }

    private int find_button(MsgArg button)
    {
        for (int i = 0; i < 2; i++)
        {
            if (button == MsgArg.Of(buttons[i]))
            {
                return i;
            }
        }
        return -1;
    }

    private void close()
    {
        Pause_Resume(mouseShown);
        release_mouse();
        Win3D_Destroy(this);
    }

    private void quit()
    {
        close();
        global::Liberty.Platform.Interop.User32.DestroyWindow(mainWindow);
    }

    private bool mouseShown;
    private TextControl? text;
    private WireButtonControl?[] buttons = new WireButtonControl?[2];
    private TextControl?[] buttonTexts = new TextControl?[2];
}

public partial class NN_Exit
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        if (!interfaceMoving)
        {
            NeuroNet_CloseWindow();
        }
        NavBar_ResumePendingEntry(true);
        NN_Pause? pause = (NN_Pause?)Win3D_Find("NN_Pause");
        if (pause != null)
        {
            pause.close();
        }
        Mouse_SetCursor("arrow", false);

        Vector lowered = new Vector(0.0f, 0.23f, 0.0f);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        create_static("ExitFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp", new Vector(0.0f, 0.23f, -1.0f) - lowered,
            null, zero, false, false, false, true, true, false, 0);
        create_static("ExitTextFrame", "Interface\\NeuroNet\\Options\\alt-f4textplain.3db",
            new Vector(0.0f, 0.26f, -1.0f) - lowered, null, zero, false, false, true, false, true, false, 0);
        text = create_text("ExitText", "PageHeader", new Vector(0.0f, 0.264f, -1.0f) - lowered, null, 0.36f, 0.03f, 0, 1, 0, false);

        string name;
        for (int i = 0; i < 2; i++)
        {
            float x = i * 0.2f - 0.22999999f;
            name = Text.Fit(CFormat.Sprintf("ExitButtonBox%d", i), 255);
            buttons[i] = create_button(name, "ui_select_item", new Vector(x + 0.13f, -0.075f, -1.0f),
                new Vector(0.089f, 0.021f, 0.0f), false, 0, 0, 0);
            name = Text.Fit(CFormat.Sprintf("ExitButtonText%d", i), 255);
            buttonTexts[i] = create_text(name, "ButtonText", new Vector(x + 0.13000001f, -0.071f, -1.0f), null, 0.27f, 0.03f,
                0, 1, 0, false);
        }

        text!.set_text_ids(IDS_EXIT_QUESTION);
        buttonTexts[0]!.set_text_ids(IDS_EXIT_YES);
        buttonTexts[1]!.set_text_ids(IDS_EXIT_NO);

        zOrder = 110;
        layer = 6;
        mouseShown = Pause_Suspend();
        KeyMap_PushHandler(this);
        ((Event.Handler)this).add(USER_YES);
        ((Event.Handler)this).add(USER_NO);
        ((Event.Handler)this).add(USER_CANCEL);
        ((Event.Handler)this).add(USER_ENTER);
        return base.setup(parent, param);
    }

    public override void draw()
    {
        if (!Mouse_IsEnabled())
        {
            Mouse_SetEnabled(true);
        }
        NeuroNet_FlushControls();
        base.draw();
    }

    public virtual bool handle(int @event)
    {
        switch (@event)
        {
            case USER_ENTER:
            case USER_YES:
                quit();
                return true;
            case USER_CANCEL:
            case USER_NO:
                close();
                return true;
        }
        return false;
    }

    public override int handle_message(uint message, MsgArg wParam, MsgArg lParam)
    {
        switch (message)
        {
            case WIN_VENDOR_SHOW_AT:
                set_offset((Vector)wParam.Ref!);
                move_to(transform.Translation);
                return 0;
            case WIN_CLICKED:
                switch (find_button(wParam))
                {
                    case 0:
                        quit();
                        return 0;
                    case 1:
                        close();
                        break;
                }
                break;
        }
        return 0;
    }
}

public static partial class Globals
{
    public static void NN_Exit_ShowShipLostMessage()
    {
        FmtStr text = new FmtStr();
        text.begin_mad_lib(IDS_YOU_ARE_DEAD);
        StoryStar_SetMissionMessage(text, MISSION_MESSAGE_SHIP_LOST);
    }

    public static void NN_Exit_Open()
    {
        if (Win3D_FindByType("NN_Exit") != null)
        {
            return;
        }

        NN_Exit? window = (NN_Exit?)Win3D_CreateWindow("NN_Exit", "NN_Exit", null, 0);
        if (window != null)
        {
            Vector position = new Vector(0.0f, 0.0f, 0.0f);
            window.handle_message(WIN_VENDOR_SHOW_AT, MsgArg.Of(position), 0);
            window.capture_mouse();
        }
    }
}

internal static partial class NN_Exit_cpp
{
    internal const uint IDS_EXIT_QUESTION = 0x726;
    internal const uint IDS_EXIT_YES = 0x727;
    internal const uint IDS_EXIT_NO = 0x728;
    internal const uint MISSION_MESSAGE_SHIP_LOST = 5;
}
