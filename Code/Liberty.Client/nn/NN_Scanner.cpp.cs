
namespace Liberty.Client;
using static Liberty.Client.NN_Scanner_cpp;

public partial class NN_Scanner : NN_Inventory, Event.Handler
{
    public override bool is_scanner()
    {
        return true;
    }

    public EquipDescList cargo = new();

    protected override void Destruct()
    {
        cargo.Delete();
        Event.Handler.Destruct(this);
        base.Destruct();
    }
}

public partial class NN_Scanner
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        bool result = base.setup(parent, param);
        if (result)
        {
            find_controls();
            if (title != null)
            {
                title.set_text_resource(IDS_SCANNER_TITLE);
            }
            if (jettisonButton != null)
            {
                jettisonButton.handle_message(WIN_HIDE, 1, 0);
            }
            if (cash != null)
            {
                cash.handle_message(WIN_HIDE, 1, 0);
            }
            if (items.toggle != null)
            {
                items.toggle.handle_message(WIN_HIDE, 1, 0);
            }
            if (cargoLabel != null)
            {
                cargoLabel.handle_message(WIN_HIDE, 1, 0);
            }
            if (fullCargoBar != null)
            {
                fullCargoBar.handle_message(WIN_HIDE, 1, 0);
                fullCargoBar = null;
            }
            select_category(INVENTORY_COMMODITIES, true);
        }
        ((Event.Handler)this).add(USER_CANCEL);
        return result;
    }

    public override void update()
    {
        if (!MayOpen())
        {
            handle_command(WIN_COMMAND_HIDE, 0, 0);
            return;
        }

        update_Own();

        uint listed = 0;
        EquipDesc? found = null;
        foreach (EquipDesc item in cargo.equip)
        {
            bool added = add_row(ref listed, item.get_arch_id(), get_category(item), item.get_count(), 0, 0, false,
                false, false, 1, 0, 0, false);
            if (found == null && added)
            {
                found = item;
            }
        }

        show_info(showShip ? items.archID : (found != null ? found.get_arch_id() : 0), 0);
        update_rows(listed);

        if (listed != count)
        {
            selected = -1;
            if (scrollBar != null)
            {
                scrollBar.handle_message(SCROLL_SET_RANGE, 0, listed - 1);
            }
            if (first != 0 && first + VISIBLE_ROWS > listed)
            {
                if (listed > VISIBLE_ROWS)
                {
                    first = listed - VISIBLE_ROWS;
                }
                else
                {
                    first = 0;
                }
                if (scrollBar != null)
                {
                    scrollBar.handle_message(SCROLL_SET_POS, first * 10, 0);
                }
            }
            count = listed;
            update();
        }

        foreach (WinControl? damage in rowDamage)
        {
            damage!.hide();
        }

        if (selected == -1)
        {
            showShip = true;
        }
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_CLICKED:
                if (arg1 == MsgArg.Of(closeButton))
                {
                    handle_command(WIN_COMMAND_HIDE, 0, 0);
                    return 1;
                }
                break;

            case SCANNER_SET_CARGO:
                items.archID = arg2.AsUInt();
                cargo.CopyFrom(arg1.AsObject<EquipDescList>()!);
                update();
                break;

            case SCANNER_SHOW:
                show();
                break;
        }
        return base.handle_message(message, arg1, arg2);
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == WIN_COMMAND_HIDE)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_END_SCAN);
            close();
            return true;
        }
        return base.handle_command(command, arg1, arg2);
    }

    public virtual bool handle(int @event)
    {
        if (NeuroNet_IsUnavailable() || @event != USER_CANCEL)
        {
            return false;
        }
        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_END_SCAN);
        close();
        return true;
    }
}

public static partial class Globals
{
    public static void NN_Scanner_Open(EquipDescList cargo, uint archID)
    {
        NeuroNet_CloseWindow();
        if (!MayOpen())
        {
            return;
        }

        Win3D? window = Win3D_CreateWindow("NN_Scanner", "NN_Scanner", null, 0);
        if (window == null)
        {
            return;
        }

        NN_Scanner? scanner = (NN_Scanner?)window.as_control();
        if (scanner != null)
        {
            scanner.move_to(SCANNER_POSITION);
            scanner.handle_message(SCANNER_SET_CARGO, MsgArg.Of(cargo), archID);
            scanner.handle_message(SCANNER_SHOW, 0, 0);
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_BEGIN_SCAN);
        }
    }
}

internal static partial class NN_Scanner_cpp
{
    public const int SCANNER_SET_CARGO = 0x49;
    public const int SCANNER_SHOW = 0x4A;
    internal const int IDS_SCANNER_TITLE = 0xBCB;
    internal static readonly Vector SCANNER_POSITION = new(0.0f, 0.076f, -1.288f);
    internal const uint VISIBLE_ROWS = 5;
    internal static WINFACTORY<NN_Scanner> factory;

    internal static bool MayOpen()
    {
        return Space_GetPlayer() != null && Win3D_Find("NeuroNetMissionMessage") == null &&
            Win3D_Find("NN_Trade") == null && !NeuroNet_IsWindowOpen() && !neuroNetDialogOpen &&
            !Timing_IsSuspended() && !Letterbox_IsOn();
    }
}
