
namespace Liberty.Client;
using static Liberty.Client.RoomControlHotspot_cpp;

public partial class RoomObject
{
    public void clear_buttons()
    {
        for (int i = 0; i < 128; i++)
        {
            buttons[i] = null;
        }
        button_count = 0;
        unknown13A8 = 0;
    }

    public void create_buttons()
    {
        unknown13A8 = 0;
        button_count = 0;
        for (int i = 0; i < room_data!.hotspots.count(); i++)
        {
            if (button_count == buttons.Length)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: too many room hotspots", "Lancer/gf/RoomControlHotspot.cpp", 37);
                break;
            }

            RoomButtonInfo? info = room_data.hotspots[i];
            int type = info!.behavior;
            RoomButton button;
            switch (type)
            {
                case 1:
                    button = new ExitDoorButton();
                    break;
                case 2:
                    button = new NewsVendorButton();
                    break;
                case 3:
                    button = new MissionVendorButton();
                    break;
                case 4:
                    button = new LaunchButton();
                    break;
                case 5:
                case 6:
                    button = new RoomButton();
                    break;
                default:
                    if (type < 7 || type > 12)
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Unknown button behavior type [%d]", "Lancer/gf/RoomControlHotspot.cpp", 65, type);
                    }
                    continue;
            }

            uint location = 0;
            if (info.roomSwitch != null)
            {
                location = locationController.location_id(@base, info.roomSwitch);
            }
            button.set(location, type);
            buttons[button_count++] = button;
        }
    }

    public void delete_buttons()
    {
        for (int i = 0; i < button_count; i++)
        {
            buttons[i]!.Delete();
            buttons[i] = null;
        }
    }

    public void update_buttons(float dt)
    {
        for (int i = 0; i < button_count; i++)
        {
            buttons[i]!.update(dt);
        }
    }

    public void activate_buttons(int unknown, int @event, uint location)
    {
        if (location == unchecked((uint)-1) || @event != 3)
        {
            return;
        }

        for (int i = 0; i < button_count; i++)
        {
            RoomButton? button = buttons[i];
            if (button!.location == location || (uint)button.type == location)
            {
                button.activate();
            }
        }
    }
}

internal static partial class RoomControlHotspot_cpp
{
}
