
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
    public override bool setup(Win3D? parent, object? param)
    {
        bool result = base.setup(parent, param);
        if (result)
        {
            find_controls();
            if (title != null)
            {
                title.replace_text_ids(IDS_SCANNER_TITLE);
            }
            if (jettisonButton != null)
            {
                jettisonButton.hide();
            }
            if (cash != null)
            {
                cash.hide();
            }
            if (cargoLabel != null)
            {
                cargoLabel.hide();
            }
            if (fullCargoBar != null)
            {
                fullCargoBar.hide();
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
            handle_command(WIN_COMMAND_HIDE, null, 0);
            return;
        }

        update_Own();

        uint listed = 0;
        EquipDesc? found = null;
        foreach (EquipDesc item in cargo.equip)
        {
            bool added = add_row(ref listed, item.get_arch_id(), get_category(item), item.get_count(), 0, 0, false,
                false, false, 1, 0, false);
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
                scrollBar.set_scroll_range(0, (int)(listed - 1));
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
                    scrollBar.set_scroll_pos((int)(first * 10));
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

    public override bool handle_message(uint message, WinControl? sender, int value)
    {
        switch (message)
        {
            case WIN_CLICKED:
                if (sender == closeButton)
                {
                    handle_command(WIN_COMMAND_HIDE, null, 0);
                    return true;
                }
                break;
        }
        return base.handle_message(message, sender, value);
    }

    public void set_cargo(EquipDescList cargo, uint archID)
    {
        items.archID = archID;
        this.cargo.CopyFrom(cargo);
        update();
        follow_dealer_ship();
    }

    public void show_scan()
    {
        show();
        follow_dealer_ship();
    }

    public override bool handle_command(int command, WinControl? sender, int value)
    {
        if (command == WIN_COMMAND_HIDE)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_END_SCAN);
            close();
            return true;
        }
        return base.handle_command(command, sender, value);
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

        Win3D? window = Win3D_CreateWindow("NN_Scanner", "NN_Scanner", null, null);
        if (window == null)
        {
            return;
        }

        NN_Scanner? scanner = (NN_Scanner?)window.as_control();
        if (scanner != null)
        {
            scanner.move_to(SCANNER_POSITION);
            scanner.set_cargo(cargo, archID);
            scanner.show_scan();
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_BEGIN_SCAN);
        }
    }
}

internal static partial class NN_Scanner_cpp
{
    internal const int IDS_SCANNER_TITLE = 0xBCB;
    internal static readonly Vector SCANNER_POSITION = new(0.0f, 0.076f, -1.288f);
    internal const uint VISIBLE_ROWS = 5;

    internal static bool MayOpen()
    {
        return Space_GetPlayer() != null && Win3D_Find("NeuroNetMissionMessage") == null &&
            Win3D_Find("NN_Trade") == null && !NeuroNet_IsWindowOpen() && !neuroNetDialogOpen &&
            !Timing_IsSuspended() && !Letterbox_IsOn();
    }
}
