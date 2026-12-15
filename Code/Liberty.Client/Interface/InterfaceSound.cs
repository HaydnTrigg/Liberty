using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public static class InterfaceSound
{
    internal static ArchetypeClient.SoundArchetype? GetSound(InterfaceSoundId index)
    {
        if (s_sounds[(int)index] == null)
        {
            ArchetypeClient.SoundArchetype? found = ArchetypeClient.IniSound.Find(new IdString(s_soundNames[(int)index]));
            s_sounds[(int)index] = found;
            if (found != null)
            {
                found.AddRef();
            }
        }
        return s_sounds[(int)index];
    }

    internal static string?[] s_soundNames = new string?[] { "ui_select_item", "ui_item_select", "ui_window_open", "ui_open_infocard", "ui_filter_select", "ui_nav_map_expand", "hud_zoom_in", "hud_zoom_out", "ui_nav_map_fade", "ui_nav_map_submenu", "hud_waypoint", "ui_typing_characters", "ui_nn_expansioncontraction", "ui_begin_scan", "ui_end_scan", "ui_new_story_star", "ui_load_cargo", "ui_equip_detach", "ui_equip_mount01", "ui_equip_mount02", "ui_equip_mount03", "ui_equip_mount04", "ui_equip_mount05", "hud_weapon_select", "hud_subtarget", "ui_incoming_missile", "ui_execute_transaction", "ui_motion_swish", "ui_toggle_mouse_flight", "ui_rollover", "ui_voice_test", "ui_effects_test", "ui_music_test", "ui_interface_test", "ui_ambiance_test", "ui_target_change", "ui_target_expand_brackets", "ui_buy_commodity", "ui_receive_money", "ui_gain_level", "ui_use_nanobots_success", "ui_use_shield_battery_success", "ui_use_nanobots_failure", "ui_use_shield_battery_failure", "hud_comm_window" };

    internal static ArchetypeClient.SoundArchetype?[] s_sounds = new ArchetypeClient.SoundArchetype?[45];

    public const int Count = 45;

    public static InterfaceSoundId Find(string? nickname)
    {
        for (int soundIndex = 0; soundIndex < Count; soundIndex++)
        {
            if (string.Equals(s_soundNames[soundIndex], nickname, global::System.StringComparison.OrdinalIgnoreCase))
            {
                return (InterfaceSoundId)soundIndex;
            }
        }

        return InterfaceSoundId.None;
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

    public static void Play(InterfaceSoundId sound)
    {
        Sound.PlayOnce(GetSound(sound), null);
    }

    public static void PlayLooped(InterfaceSoundId sound)
    {
        ArchetypeClient.SoundArchetype? soundArchetype = GetSound(sound);
        PlayOptions soundParameters = new();
        soundParameters.Loop = true;
        Sound.PlayOnce(soundArchetype, soundParameters);
    }

    public static void PlayOrRestart(InterfaceSoundId sound)
    {
        Sound.PlayOrRestart(GetSound(sound), null);
    }

    public static void PlayRollover()
    {
        if (ClientMain.InIntro() || FrameTiming.IsSuspended())
        {
            Sound.Play(GetSound(InterfaceSoundId.Rollover), null, false);
        }
    }

    public static void Shutdown()
    {
        for (int soundIndex = 0; soundIndex < Count; soundIndex++)
        {
            if (s_sounds[soundIndex] is { } sound)
            {
                sound.Release();
                s_sounds[soundIndex] = null;
            }
        }
    }

    public static void Startup()
    {
        global::System.Array.Clear(s_sounds);
    }

    public static void Stop(InterfaceSoundId sound)
    {
        Sound.StopAll(s_sounds[(int)sound]);
    }
}
