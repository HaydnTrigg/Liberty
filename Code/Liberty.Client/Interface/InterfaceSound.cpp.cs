
namespace Liberty.Client;
using static Liberty.Client.InterfaceSound_cpp;

public static partial class Globals
{
    public static void InterfaceSound_Startup()
    {
        global::System.Array.Clear(sounds);
    }

    public static void InterfaceSound_Shutdown()
    {
        for (int i = 0; i < INTERFACE_SOUND_COUNT; i++)
        {
            if (sounds[i] != null)
            {
                sounds[i]!.Release();
                sounds[i] = null;
            }
        }
    }

    public static void InterfaceSound_Play(int sound)
    {
        Sound_PlayOnce(GetSound(sound), null, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>());
    }

    public static void InterfaceSound_PlayOrRestart(int sound)
    {
        Sound_PlayOrRestart(GetSound(sound), null, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>());
    }

    public static int InterfaceSound_Find(string? nickname)
    {
        for (int i = 0; i < INTERFACE_SOUND_COUNT; i++)
        {
            if (CRuntime.StrICmp(soundNames[i], nickname) == 0)
            {
                return i;
            }
        }

        return -1;
    }

    public static void InterfaceSound_PlayLooped(int sound)
    {
        Archetype_Client.ISound? arch = GetSound(sound);
        SoundParams @params = new();
        @params.loop = 1;
        Sound_PlayOnce(arch, @params, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>());
    }

    public static void InterfaceSound_Stop(int sound)
    {
        Sound_StopAll(sounds[sound]);
    }

    public static void InterfaceSound_PlayRollover()
    {
        if (Main_InIntro() || Timing_IsSuspended())
        {
            Sound_Play(GetSound(INTERFACE_SOUND_ROLLOVER), null, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>(), false);
        }
    }

    public static bool InterfaceSound_IsPlaying()
    {
        for (int i = 0; i < INTERFACE_SOUND_COUNT; i++)
        {
            if (sounds[i] != null && Sound_CountPlaying(sounds[i]) != 0)
            {
                return true;
            }
        }

        return false;
    }
}

internal static partial class InterfaceSound_cpp
{
    internal static string?[] soundNames = new string?[] { "ui_select_item", "ui_item_select", "ui_window_open", "ui_open_infocard", "ui_filter_select", "ui_nav_map_expand", "hud_zoom_in", "hud_zoom_out", "ui_nav_map_fade", "ui_nav_map_submenu", "hud_waypoint", "ui_typing_characters", "ui_nn_expansioncontraction", "ui_begin_scan", "ui_end_scan", "ui_new_story_star", "ui_load_cargo", "ui_equip_detach", "ui_equip_mount01", "ui_equip_mount02", "ui_equip_mount03", "ui_equip_mount04", "ui_equip_mount05", "hud_weapon_select", "hud_subtarget", "ui_incoming_missile", "ui_execute_transaction", "ui_motion_swish", "ui_toggle_mouse_flight", "ui_rollover", "ui_voice_test", "ui_effects_test", "ui_music_test", "ui_interface_test", "ui_ambiance_test", "ui_target_change", "ui_target_expand_brackets", "ui_buy_commodity", "ui_receive_money", "ui_gain_level", "ui_use_nanobots_success", "ui_use_shield_battery_success", "ui_use_nanobots_failure", "ui_use_shield_battery_failure", "hud_comm_window" };
    internal static Archetype_Client.ISound?[] sounds = new Archetype_Client.ISound?[45];

    internal static Archetype_Client.ISound? GetSound(int index)
    {
        if (sounds[index] == null)
        {
            sounds[index] = SoundArch_Find(new ID_String(soundNames[index]));
            if (sounds[index] != null)
            {
                sounds[index]!.AddRef();
            }
        }
        return sounds[index];
    }
}
