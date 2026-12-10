
namespace Liberty.Client;
using static Liberty.Client.NN_Pause_cpp;

public partial class NN_Pause
{
    public NN_Pause()
    {
        closing = false;
    }

    protected override void Destruct()
    {
        KeyMap_RemoveHandler(this);
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        NeuroNet_CloseWindow();
        NavBar_ResumePendingEntry(true);
        Rollover_Hide();
        Mouse_SetCursor("arrow", false);

        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        create_static("Pause_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", new Vector(0.0f, 0.0f, -1.0f), null,
            zero, false, false, false, true, true, false, true, 0, 0, false, zero);
        create_static("PauseFrame", "Interface\\NeuroNet\\Options\\escapewindow2.cmp", new Vector(0.0f, 0.009000003f, -1.0f),
            null, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
        title = create_text("PauseTitle", "PageHeader", new Vector(-1.4901161e-8f, 0.22000001f, -1.0f), null, 0.35f, 0.03f,
            2.7f, 0, 1, 0, false);

        int count;
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            if (scriptSequences.all_skippable() && locationController.@base != 0)
            {
                actions[1] = PAUSE_SAVE;
                actions[2] = PAUSE_LOAD;
                actions[3] = PAUSE_OPTIONS;
                actions[4] = PAUSE_QUIT;
                count = 5;
            }
            else
            {
                actions[1] = PAUSE_LOAD;
                actions[2] = PAUSE_OPTIONS;
                actions[3] = PAUSE_QUIT;
                count = 4;
            }
        }
        else
        {
            actions[1] = PAUSE_MP6;
            actions[2] = PAUSE_MP7;
            actions[3] = PAUSE_OPTIONS;
            actions[4] = PAUSE_QUIT;
            count = 5;
        }
        actions[0] = PAUSE_RESUME;

        Vector start = new Vector(0.0f, 0.149f, 0.0f);
        float spacing = 0.0825f;
        if (count == 4)
        {
            start.Y = 0.12837501f;
            spacing = 0.096250005f;
        }

        string name;
        for (int i = 0; i < count; i++)
        {
            Vector position = start - new Vector(0.0f, i * spacing, 0.0f);
            name = Text.Fit(CFormat.Sprintf("PauseButtonBox%d", i), 255);
            buttons[i] = create_button(name, null, new Vector(0.0f, position.Y, -1.0f), new Vector(0.175f, 0.028f, 0.0f), false,
                false, 0, 0, 0);
            if (i == count - 1)
            {
                buttons[i]!.flush = true;
            }
            name = Text.Fit(CFormat.Sprintf("PauseButtonText%d", i), 255);
            buttonTexts[i] = create_text(name, "ButtonText", new Vector(1.0244548e-8f, position.Y + 0.005f, -1.0f), null,
                0.27f, 0.03f, 1.5f, 0, 1, 0, false);
        }
        for (int i = count; i < 5; i++)
        {
            buttons[i] = null;
            buttonTexts[i] = null;
            actions[i] = PAUSE_CLOSE;
        }

        title!.set_text_resource((uint)(global::Liberty.Game.Common.Globals.SinglePlayer() ? 0x71C : 0x724));

        for (int i = 0; i < count; i++)
        {
            uint text;
            uint toolTip;
            switch (actions[i])
            {
                case PAUSE_RESUME:
                    text = 0x71D;
                    toolTip = 0x33A;
                    break;
                case PAUSE_SAVE:
                    text = 0x71E;
                    toolTip = 0x33B;
                    break;
                case PAUSE_LOAD:
                    text = 0x71F;
                    toolTip = 0x33C;
                    break;
                case PAUSE_OPTIONS:
                    text = 0x720;
                    toolTip = 0x33D;
                    break;
                case PAUSE_QUIT:
                    text = 0x721;
                    toolTip = 0x33E;
                    break;
                case PAUSE_MP6:
                    text = 0x752;
                    toolTip = 0x33F;
                    break;
                case PAUSE_MP7:
                    text = 0x725;
                    toolTip = 0x340;
                    break;
                default:
                    continue;
            }
            buttonTexts[i]!.handle_message(TEXT_SET_IDS, text, 0);
            buttons[i]!.handle_message(WIN_SET_TOOLTIP, toolTip, 0);
        }

        zOrder = 100;
        layer = 6;
        mouseShown = Pause_Suspend();
        KeyMap_PushHandler(this);
        ((Event.Handler)this).add(USER_ENTER);
        ((Event.Handler)this).add(USER_CANCEL);
        ((Event.Handler)this).add(USER_PAUSE);
        return base.setup(parent, param);
    }

    public virtual bool handle(int @event)
    {
        switch (@event)
        {
            case USER_CANCEL:
            case USER_ENTER:
            case USER_PAUSE:
                action(PAUSE_RESUME);
                return true;
        }
        return false;
    }

    public override bool handle_command(int message, MsgArg arg1, MsgArg arg2)
    {
        if (message == CONFIRM_ANSWERED)
        {
            handle_message(CONFIRM_ANSWERED, arg1, arg2);
        }
        return false;
    }

    public override void update()
    {
        base.update();
        if (!Mouse_IsEnabled())
        {
            Mouse_SetEnabled(true);
        }
        if (closing)
        {
            Win3D_Destroy(this);
        }
    }

    public override void draw()
    {
        NeuroNet_FlushControls();
        base.draw();
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case CONFIRM_ANSWERED:
                if (arg1 == 1)
                {
                    KeyMap_SendEvent(USER_EXIT_GAME, false);
                    Pause_Resume(mouseShown);
                    release_mouse();
                    closing = true;
                }
                break;
            case WIN_VENDOR_SHOW_AT:
                set_offset((Vector)arg1.Ref!);
                move_to(transform.Translation);
                return 0;
            case WIN_CLICKED:
            {
                int button = find_button(arg1);
                if (button != -1)
                {
                    action(actions[button]);
                }
                break;
            }
        }
        return 0;
    }

    public void action(int action)
    {
        string text = "";

        switch (action)
        {
            case PAUSE_CLOSE:
            case PAUSE_RESUME:
                close();
                break;
            case PAUSE_SAVE:
                Timing_Suspend(true);
                close();
                LoadSave_Open(LOADSAVE_SAVE);
                Timing_Suspend(false);
                break;
            case PAUSE_LOAD:
                Timing_Suspend(true);
                close();
                LoadSave_Open(LOADSAVE_LOAD);
                Timing_Suspend(false);
                break;
            case PAUSE_OPTIONS:
            {
                Timing_Suspend(true);
                close();
                Win3D? window = Win3D_CreateWindow("NN_Preferences", "NN_Preferences", null, 0);
                if (window != null)
                {
                    ((WinControl)window).capture_mouse();
                }
                Timing_Suspend(false);
                break;
            }
            case PAUSE_QUIT:
                LoadResourceString(IDS_QUIT_TO_MAIN_MENU, ref text, 1024);
                LoadSave_Confirm(this, text, null);
                break;
            case PAUSE_MP6:
                Intro_SetReturnMode(INTRO_RETURN_CHARACTERS);
                KeyMap_SendEvent(USER_EXIT_GAME, false);
                close();
                break;
            case PAUSE_MP7:
                Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
                LoadResourceString(IDS_CONFIRM_LEAVE_SERVER, ref text, 1024);
                LoadSave_Confirm(this, text, null);
                break;
        }
    }

    public void close()
    {
        Pause_Resume(mouseShown);
        release_mouse();
        Win3D_Destroy(this);
    }
}

public static partial class Globals
{
    public static void Pause_Open()
    {
        if (neuroNetDialogOpen || Timing_IsSuspended() || locationController.changing_location)
        {
            return;
        }
        if (Mouse_IsEnabled() && !Player_InBase() && Space_GetPlayer() == null)
        {
            return;
        }
        if (Win3D_FindByType("NN_Pause") != null)
        {
            return;
        }

        NN_Pause? window = (NN_Pause?)Win3D_CreateWindow("NN_Pause", "NN_Pause", null, 0);
        if (window != null)
        {
            Vector position = new Vector(0.0f, 0.0f, 0.0f);
            window.handle_message(WIN_VENDOR_SHOW_AT, MsgArg.Of(position), 0);
            window.capture_mouse();
        }
    }

    public static bool Pause_Suspend()
    {
        Timing_Suspend(true);
        bool mouse = Mouse_IsEnabled();
        Mouse_SetEnabled(true);
        return mouse;
    }

    public static void Pause_Resume(bool mouse)
    {
        Timing_Suspend(false);
        Mouse_SetEnabled(mouse);
    }
}

internal static partial class NN_Pause_cpp
{
    internal static WINFACTORY<NN_Pause> factory;
    internal const uint IDS_CONFIRM_LEAVE_SERVER = 0x76B;
}
