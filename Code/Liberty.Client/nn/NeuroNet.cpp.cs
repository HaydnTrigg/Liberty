
namespace Liberty.Client;
using static Liberty.Client.NeuroNet_cpp;

public static partial class Globals
{
    public static void NeuroNet_Create(bool createButtons)
    {
        if (openMainButton != null)
        {
            return;
        }

        keepStoryObjectives = false;
        KnowledgeMap_Create();
        InfocardMap_Create();
        if (createButtons)
        {
            Win3D_CreateWindow("NN_MainButton", "NN_MainButton", null, 0);
        }
        Messaging_Init();
    }

    public static void NeuroNet_Destroy()
    {
        if (openMainButton != null)
        {
            openMainButton.on_close();
            openMainButton.Delete();
        }
        if (tradeWindow != null)
        {
            tradeWindow.handle_message(WIN_COMMAND_HIDE, 0, 0);
        }
        KnowledgeMap_Destroy();
        InfocardMap_Destroy();
        ArrivalText_Close();
        StoryStar_ClearObjectives();
        MissionMessage_Close();
    }

    public static bool NeuroNet_IsUnavailable()
    {
        if (neuroNetDialogOpen || !Mouse_IsEnabled() || Timing_IsSuspended() || locationController.changing_location)
        {
            return true;
        }
        if (Player_InBase())
        {
            return false;
        }
        return Space_GetPlayer() == null;
    }

    public static bool NeuroNet_IsWindowOpen()
    {
        return openMainButton != null && openMainButton.is_window_open();
    }

    public static void NeuroNet_CloseWindow()
    {
        if (openMainButton != null)
        {
            openMainButton.close_window();
        }
    }

    public static void NeuroNet_SetWindowPosition(uint id, in Vector position)
    {
        if (openMainButton != null)
        {
            openMainButton.set_window_position(id, position);
        }
    }

    public static Win3D? NeuroNet_GetButton(uint id)
    {
        if (openMainButton == null)
        {
            return null;
        }
        return openMainButton.get_button(id);
    }

    internal static uint NeuroNet_OnClick_clickSound;
    internal static bool NeuroNet_OnClick_clickSound_guard;

    public static void NeuroNet_OnClick(uint message, uint wParam, uint lParam)
    {
        if (!Mouse_IsEnabled() || neuroNetDialogOpen)
        {
            return;
        }

        if (!Player_InBase())
        {
            HUD_WindowMessage(message, wParam, lParam);
            return;
        }

        if (openMainButton == null || NavBar_IsVendorOpen() || openMainButton.is_window_open())
        {
            return;
        }

        if (!NeuroNet_OnClick_clickSound_guard)
        {
            NeuroNet_OnClick_clickSound = CreateID("click_on_characters_and_buttons");
            NeuroNet_OnClick_clickSound_guard = true;
        }
        using ToolTipInfo tip = new();
        tip.ids = IDS_CLICK_TIP;
        if (InCityscape())
        {
            tip.ids = IDS_CLICK_TIP_CITYSCAPE;
        }
        tip.id = (int)tip.ids;
        Rollover_ShowTip(tip, 8.0f);
        Messaging_Say(NeuroNet_OnClick_clickSound, false);
    }

    public static void NeuroNet_FlushControls()
    {
        WireControls_Flush();
        WireControls_Begin();
        ButtonControl_Flush();
        ButtonControl_Load();
        Font_Flush();
    }

    public static RGBA NeuroNet_GetGaugeColor(float share)
    {
        if (share < 0.25f)
        {
            return colorLightBlueAlpha;
        }
        if (share < 0.5f)
        {
            return new RGBA(0xFF, 0x80, 0x40, 0xFF);
        }
        if (!(share > 0.75f))
        {
            return new RGBA(0xFF, 0x40, 0x40, 0xFF);
        }

        float phase = Win3D_GetBlinkTime();
        float level = Win3D_GetBlink() ? 1.0f - phase : phase;
        RGBA color = new RGBA();
        color.a = 0xFF;
        color.r = (byte)FloatToInt(255.0f * level);
        color.g = (byte)FloatToInt(color.r * level);
        color.b = color.g;
        return color;
    }

    public static int NeuroNet_GetAttitude(GameObject? player, GameObject? @object)
    {
        float attitude = 0;
        if (player != null && @object != null && @object.get_attitude_towards(ref attitude, player) == 0)
        {
            if (attitude <= Reputation.HOSTILE_REPUTATION)
            {
                return -1;
            }
            if (attitude >= Reputation.FRIENDLY_REPUTATION)
            {
                return 1;
            }
        }
        return 0;
    }

    public static RGBA NeuroNet_GetObjectColor(GameObject? player, GameObject? @object)
    {
        if (@object == null || player == null)
        {
            return colorWhite;
        }

        GameObject? found = ObjDB_FindByID(@object.get_id(), (int)OBJDB_SHIP);
        if (found != null)
        {
            if (((Ship)found).tradeRequested)
            {
                return colorPurple;
            }
            if (found.is_player())
            {
                CShip? ship = CShip.cast(found);
                if (ship != null && ship.groupID != 0)
                {
                    GameObject? own = Space_GetPlayer();
                    if (own != null && CShip.cast(own)!.groupID == ship.groupID)
                    {
                        return colorPink;
                    }
                }
            }
        }

        float attitude = 0;
        if (@object.get_attitude_towards(ref attitude, player) != 0)
        {
            return colorWhite;
        }
        return NeuroNet_GetReputationColor(attitude);
    }

    public static RGBA NeuroNet_GetReputationColor(float reputation)
    {
        if (reputation <= Reputation.HOSTILE_REPUTATION)
        {
            return colorRed;
        }
        if (reputation >= Reputation.FRIENDLY_REPUTATION)
        {
            return colorGreen;
        }
        return colorWhite;
    }

    public static int NeuroNet_GetReputationLevel(float reputation)
    {
        if (reputation <= Reputation.HOSTILE_REPUTATION)
        {
            return 0;
        }
        if (reputation <= UNFRIENDLY_REPUTATION)
        {
            return 1;
        }
        if (reputation >= Reputation.FRIENDLY_REPUTATION)
        {
            return 4;
        }
        if (reputation > LIKED_REPUTATION)
        {
            return 3;
        }
        return 2;
    }

    public static uint NeuroNet_GetTypeName(uint type)
    {
        foreach (var name in TYPE_NAMES)
        {
            if (name.type == type)
            {
                return name.ids;
            }
        }
        return 0;
    }

    public static void NeuroNet_Watch(Simple? @object)
    {
        WatchedObject key = new WatchedObject(@object);
        bool missing = Std.find_if(watchedObjects.begin(), watchedObjects.end(), w => w.Equal(key)) == watchedObjects.end();
        key.Delete();
        if (missing)
        {
            watchedObjects.emplace_back(new WatchedObject(@object));
        }
    }

    public static void NeuroNet_Unwatch(Simple? @object)
    {
        WatchedObject key = new WatchedObject(@object);
        var it = Std.find_if(watchedObjects.begin(), watchedObjects.end(), w => w.Equal(key));
        key.Delete();
        if (it != watchedObjects.end())
        {
            it.Value.Delete();
            watchedObjects.erase(it);
        }
    }
}

internal static partial class NeuroNet_cpp
{
    internal const float UNFRIENDLY_REPUTATION = -0.2f;
    internal const float LIKED_REPUTATION = 0.2f;
    internal const uint IDS_CLICK_TIP = 0x45E;
    internal const uint IDS_CLICK_TIP_CITYSCAPE = 0x3A0;
    internal static readonly (uint type, uint ids)[] TYPE_NAMES =
    {
        (OBJ_NONE, 0x708),
        (OBJ_MOON, 0x708),
        (OBJ_PLANET, 0x709),
        (OBJ_SUN, 0x70A),
        (OBJ_BLACKHOLE, 0x70B),
        (OBJ_SATELLITE, 0x70C),
        (OBJ_DOCKING_RING, 0x70D),
        (OBJ_JUMP_GATE, 0x70E),
        (OBJ_TRADELANE_RING, 0x70F),
        (OBJ_STATION, 0x710),
        (OBJ_WAYPOINT, 0x711),
        (OBJ_AIRLOCK_GATE, 0x712),
        (OBJ_JUMP_HOLE, 0x713),
        (OBJ_WEAPONS_PLATFORM, 0x714),
        (OBJ_DESTROYABLE_DEPOT, 0x715),
        (OBJ_NON_TARGETABLE, 0x716),
        (OBJ_MISSION_SATELLITE, 0x717),
        (OBJ_FIGHTER, 0x718),
        (OBJ_FREIGHTER, 0x719),
        (OBJ_GUNBOAT, 0x71A),
        (OBJ_CRUISER, 0x71B),
    };

    internal static bool InCityscape()
    {
        RoomObject? room = locationController.get_current_room();
        BaseData? @base = locationController.get_current_base_data();
        return room != null && @base != null && room.room == MakeLocationID(@base.get_base_id(), "Cityscape");
    }
}
