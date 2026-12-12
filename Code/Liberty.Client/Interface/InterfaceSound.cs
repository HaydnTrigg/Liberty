using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public static class InterfaceSound
{
    internal static ArchetypeClient.SoundArchetype? GetSound(int index)
    {
        if (s_sounds[index] == null)
        {
            s_sounds[index] = ArchetypeClient.IniSound.Find(new IdString(s_soundNames[index]));
            if (s_sounds[index] != null)
            {
                s_sounds[index]!.AddRef();
            }
        }
        return s_sounds[index];
    }

    internal static string?[] s_soundNames = new string?[] { "ui_select_item", "ui_item_select", "ui_window_open", "ui_open_infocard", "ui_filter_select", "ui_nav_map_expand", "hud_zoom_in", "hud_zoom_out", "ui_nav_map_fade", "ui_nav_map_submenu", "hud_waypoint", "ui_typing_characters", "ui_nn_expansioncontraction", "ui_begin_scan", "ui_end_scan", "ui_new_story_star", "ui_load_cargo", "ui_equip_detach", "ui_equip_mount01", "ui_equip_mount02", "ui_equip_mount03", "ui_equip_mount04", "ui_equip_mount05", "hud_weapon_select", "hud_subtarget", "ui_incoming_missile", "ui_execute_transaction", "ui_motion_swish", "ui_toggle_mouse_flight", "ui_rollover", "ui_voice_test", "ui_effects_test", "ui_music_test", "ui_interface_test", "ui_ambiance_test", "ui_target_change", "ui_target_expand_brackets", "ui_buy_commodity", "ui_receive_money", "ui_gain_level", "ui_use_nanobots_success", "ui_use_shield_battery_success", "ui_use_nanobots_failure", "ui_use_shield_battery_failure", "hud_comm_window" };

    internal static ArchetypeClient.SoundArchetype?[] s_sounds = new ArchetypeClient.SoundArchetype?[45];

    public const int AmbianceTest = 34;

    public const int BeginScan = 13;

    public const int BuyCommodity = 37;

    public const int CommWindow = 44;

    public const int Count = 45;

    public const int EffectsTest = 31;

    public const int EndScan = 14;

    public const int EquipDetach = 17;

    public const int EquipMount01 = 18;

    public const int EquipMount02 = 19;

    public const int EquipMount03 = 20;

    public const int EquipMount04 = 21;

    public const int EquipMount05 = 22;

    public const int GainLevel = 39;

    public const int IncomingMissile = 25;

    public const int InterfaceTest = 33;

    public const int LoadCargo = 16;

    public const int MotionSwish = 27;

    public const int MusicTest = 32;

    public const int NavMapExpand = 5;

    public const int NavMapFade = 8;

    public const int NavMapSubMenu = 9;

    public const int NewStoryStar = 15;

    public const int ReceiveMoney = 38;

    public const int Rollover = 29;

    public const int SelectItem = 0;

    public const int Subtarget = 24;

    public const int TargetChange = 35;

    public const int TargetExpandBrackets = 36;

    public const int ToggleMouseFlight = 28;

    public const int Typing = 11;

    public const int UseNanobotsFailure = 42;

    public const int UseNanobotsSuccess = 40;

    public const int UseShieldBatteryFailure = 43;

    public const int UseShieldBatterySuccess = 41;

    public const int VoiceTest = 30;

    public const int Waypoint = 10;

    public const int WeaponSelect = 23;

    public const int WindowOpen = 2;

    public const int ZoomIn = 6;

    public const int ZoomOut = 7;

    public static int Find(string? nickname)
    {
        for (int soundIndex = 0; soundIndex < Count; soundIndex++)
        {
            if (string.Equals(s_soundNames[soundIndex], nickname, global::System.StringComparison.OrdinalIgnoreCase))
            {
                return soundIndex;
            }
        }

        return -1;
    }

    public static bool IsPlaying()
    {
        for (int soundIndex = 0; soundIndex < Count; soundIndex++)
        {
            if (s_sounds[soundIndex] != null && Sound.CountPlaying(s_sounds[soundIndex]) != 0)
            {
                return true;
            }
        }

        return false;
    }

    public static void Play(int sound)
    {
        Sound.PlayOnce(GetSound(sound), null);
    }

    public static void PlayLooped(int sound)
    {
        ArchetypeClient.SoundArchetype? soundArchetype = GetSound(sound);
        PlayOptions soundParameters = new();
        soundParameters.Loop = true;
        Sound.PlayOnce(soundArchetype, soundParameters);
    }

    public static void PlayOrRestart(int sound)
    {
        Sound.PlayOrRestart(GetSound(sound), null);
    }

    public static void PlayRollover()
    {
        if (ClientMain.InIntro() || FrameTiming.IsSuspended())
        {
            Sound.Play(GetSound(Rollover), null, false);
        }
    }

    public static void Shutdown()
    {
        for (int soundIndex = 0; soundIndex < Count; soundIndex++)
        {
            if (s_sounds[soundIndex] != null)
            {
                s_sounds[soundIndex]!.Release();
                s_sounds[soundIndex] = null;
            }
        }
    }

    public static void Startup()
    {
        global::System.Array.Clear(s_sounds);
    }

    public static void Stop(int sound)
    {
        Sound.StopAll(s_sounds[sound]);
    }
}
