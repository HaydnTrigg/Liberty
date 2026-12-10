
namespace Liberty.Client;
using static Liberty.Client.config_cpp;

public partial class ClientConfig
{
    public void load(CommandLine command_line)
    {
        foreach (DebugOption option in debugOptions)
        {
            options[(int)option.id] = option.value;
        }

        ini_file = PRODUCT_INI_FILE;
        data_path = "..\\Data";
        runInactive = true;
        skipMachineWarnings = false;

        display.color_bpp = -1;
        display.depth_bpp = -1;
        display.stencil_bpp = 0;
        display.width = 1024;
        display.height = 768;
        display.present_interval = 1;
        display.buffer_count = 2;
        display.unknown24 = true;
        display.refresh_rate = 60;
        display.adapter = -1;
        display.fullscreen = true;

        int movies = 0;
        using INI_Reader ini = new();
        if (ini.open(ini_file, false))
        {
            while (ini.read_header())
            {
                if (ini.is_header(PRODUCT_NAME))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("data path"))
                        {
                            data_path = ini.get_value_string();
                        }
                    }
                }
                else if (ini.is_header("Startup"))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("movie_file") && movies < 3)
                        {
                            movie_files[movies++] = Text.Fit(ini.get_value_string(), 259);
                        }
                    }
                }
                else if (ini.is_header("Data"))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("gate_tunnels"))
                        {
                            gate_tunnels = ini.get_value_string();
                        }
                        else if (ini.is_value("jump_effect"))
                        {
                            jump_effect = ini.get_value_string();
                        }
                    }
                }
            }
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), PRODUCT_CONFIG_ERROR, "Lancer/config.cpp", 180,
                ini_file);
        }

        for (uint i = 0; i < command_line.count; i++)
        {
            string word = command_line.words[i]!;
            if (CRuntime.CharAt(word, 0) != '+' && CRuntime.CharAt(word, 0) != '-')
            {
                continue;
            }

            switch (CRuntime.toupper(CRuntime.CharAt(word, 1)))
            {
                case 'Q':
                    skipMachineWarnings = true;
                    break;
            }
        }
    }
}

public static partial class Globals
{

    public static void CensusConfig(CensusWriter census)
    {
        census.section("client.config");
        using CensusScope scope = new(census, "config");
        census.text("ini_file", clientConfig.ini_file);
        census.text("data_path", clientConfig.data_path);
        for (int i = 0; i < 3; i++)
        {
            string key = Text.Fit(CFormat.Sprintf("movie_file[%d]", i), 31);
            census.text(key, clientConfig.movie_files[i]);
        }
        census.text("gate_tunnels", clientConfig.gate_tunnels);
        census.text("jump_effect", clientConfig.jump_effect);
        census.flag("run_inactive", clientConfig.runInactive);
        census.flag("skip_machine_warnings", clientConfig.skipMachineWarnings);
        foreach (DebugOption option in debugOptions)
        {
            using CensusScope element = new(census, "option %s", option.name);
            census.integer("value", clientConfig.options[(int)option.id]);
        }
    }
}

internal static partial class config_cpp
{
    public partial class DebugOption
    {
        public ConfigOption id;
        public string? name;
        public int value;
    }

    internal static DebugOption[] debugOptions =
    [
        new() { id = CONFIG_OUTLINES, name = "[OUTLINES]", value = 0 },
        new() { id = CONFIG_PHYS_WIRES, name = "PHYS WIRES", value = 0 },
        new() { id = CONFIG_PHYS_SPHERES, name = "PHYS SPHERES", value = 0 },
        new() { id = CONFIG_SHIELDS, name = "SHIELDS", value = 0 },
        new() { id = CONFIG_PHANTOMS, name = "PHANTOMS", value = 0 },
        new() { id = CONFIG_HOTSPOTS, name = "HOTSPOTS", value = 0 },
        new() { id = CONFIG_INTERFACE, name = "[INTERFACE]", value = 1 },
        new() { id = CONFIG_BUTTONS, name = "BUTTONS", value = 0 },
        new() { id = CONFIG_TEXT, name = "TEXT", value = 1 },
        new() { id = CONFIG_NEURONET, name = "NEURONET", value = 2 },
        new() { id = CONFIG_HUD, name = "HUD", value = 1 },
        new() { id = CONFIG_TARGET_WINDOW_LOCK, name = "TARGET WINDOW LOCK", value = 0 },
        new() { id = CONFIG_AUTO_OPEN_TARGET_WINDOW, name = "AUTO OPEN TARGET WINDOW", value = 1 },
        new() { id = CONFIG_DRAW_MOUSE, name = "DRAW MOUSE", value = 1 },
        new() { id = CONFIG_DISPLAY_SHIP_IDS, name = "DISPLAY SHIP IDS", value = 0 },
        new() { id = CONFIG_DISPLAY_INTERFACE_TIMING, name = "DISPLAY INTERFACE TIMING", value = 0 },
        new() { id = CONFIG_DISPLAY_PLAYER_STATS, name = "DISPLAY PLAYER STATS", value = 0 },
        new() { id = CONFIG_SWITCHING_TARGETS_CLEARS_MANEUVER, name = "SWITCHING TARGETS CLEARS MANEUVER", value = 1 },
        new() { id = CONFIG_SHIP_WIRES, name = "SHIP WIRES", value = 1 },
        new() { id = CONFIG_DRAW_TEXT_CONTROLS, name = "DRAW TEXT CONTROLS", value = 1 },
        new() { id = CONFIG_DRAW_BUTTON_CONTROLS, name = "DRAW BUTTON CONTROLS", value = 1 },
        new() { id = CONFIG_DRAW_STATIC_CONTROLS, name = "DRAW STATIC CONTROLS", value = 1 },
        new() { id = CONFIG_DRAW_SCROLL_BAR_CONTROLS, name = "DRAW SCROLL BAR CONTROLS", value = 1 },
        new() { id = CONFIG_INVERSE_MOUSE, name = "INVERSE MOUSE", value = 0 },
        new() { id = CONFIG_LIGHTING, name = "LIGHTING", value = 2 },
        new() { id = CONFIG_BACKGROUND, name = "[BACKGROUND]", value = 1 },
        new() { id = CONFIG_STARS, name = "STARS", value = 1 },
        new() { id = CONFIG_OBJECTS, name = "[OBJECTS]", value = 1 },
        new() { id = CONFIG_CHARACTERS, name = "CHARACTERS", value = 1 },
        new() { id = CONFIG_SHIPS, name = "SHIPS", value = 1 },
        new() { id = CONFIG_PROJECTILES, name = "PROJECTILES", value = 1 },
        new() { id = CONFIG_DEBRIS, name = "DEBRIS", value = 1 },
        new() { id = CONFIG_SOLAR, name = "SOLAR", value = 1 },
        new() { id = CONFIG_ASTEROIDS, name = "ASTEROIDS", value = 1 },
        new() { id = CONFIG_DYN_ASTEROIDS, name = "DYN_ASTEROIDS", value = 1 },
        new() { id = CONFIG_PLANETS, name = "PLANETS", value = 1 },
        new() { id = CONFIG_SUN, name = "SUN", value = 1 },
        new() { id = CONFIG_EFFECTS, name = "[EFFECTS]", value = 1 },
        new() { id = CONFIG_PARTICLES, name = "PARTICLES", value = 1 },
        new() { id = CONFIG_NEBULA, name = "NEBULA", value = 1 },
        new() { id = CONFIG_SUN_EFFECTS, name = "SUN_EFFECTS", value = 1 },
        new() { id = CONFIG_FLASHLIGHTS, name = "FLASHLIGHTS", value = 1 },
        new() { id = CONFIG_TRADE_LANES, name = "TRADE_LANES", value = 1 },
        new() { id = CONFIG_SHADOWS, name = "SHADOWS", value = 1 },
        new() { id = CONFIG_ASTEROID_EXT, name = "ASTEROID_EXT", value = 2 },
        new() { id = CONFIG_AUDIO, name = "[AUDIO]", value = 1 },
        new() { id = CONFIG_VOL_MUSIC, name = "VOL_MUSIC", value = 0 },
        new() { id = CONFIG_VOL_VOICE, name = "VOL_VOICE", value = 0 },
        new() { id = CONFIG_VOL_SFX, name = "VOL_SFX", value = 0 },
        new() { id = CONFIG_VOL_INTERFACE, name = "VOL_INTERFACE", value = 0 },
        new() { id = CONFIG_VOL_AMBIENCE, name = "VOL_AMBIENCE", value = 0 },
        new() { id = CONFIG_VOICE_PROFILE_OFFSET, name = "VOICE PROFILE OFFSET", value = 0 },
        new() { id = CONFIG_PITCH_BEND_SOUNDS, name = "PITCH_BEND_SOUNDS", value = 1 },
        new() { id = CONFIG_PLAYER, name = "[PLAYER]", value = 0 },
        new() { id = CONFIG_AUTO_AIM, name = "AUTO_AIM", value = 0 },
        new() { id = CONFIG_DISABLE_COLLIDE, name = "DISABLE_COLLIDE", value = 0 },
        new() { id = CONFIG_SURFACE_HIT_EFFECTS, name = "SURFACE_HIT_EFFECTS", value = 1 },
        new() { id = CONFIG_SPLASH_HIT_EFFECTS, name = "SPLASH_HIT_EFFECTS", value = 0 },
        new() { id = CONFIG_MISC, name = "[MISC]", value = 0 },
        new() { id = CONFIG_AMBIENT, name = "AMBIENT", value = 0 },
        new() { id = CONFIG_DETAIL_LEVELS, name = "DETAIL_LEVELS", value = 0 },
        new() { id = CONFIG_CHAR_PLACES, name = "CHAR_PLACES", value = 0 },
        new() { id = CONFIG_LIKE_PETAL, name = "LIKE_PETAL", value = 0 },
        new() { id = CONFIG_LIGHTS_DEBUG, name = "LIGHTS_DEBUG", value = 0 },
        new() { id = CONFIG_ALCHEMY_LOD, name = "ALCHEMY_LOD", value = 1 },
        new() { id = CONFIG_COMM_LOG, name = "COMM_LOG", value = 0 },
        new() { id = CONFIG_ALCHEMY_DEBUG, name = "[ALCHEMY_DEBUG]", value = 1 },
        new() { id = CONFIG_BATCH_PARTICLES, name = "BATCH_PARTICLES", value = 0 },
        new() { id = CONFIG_USE_DYN_VB, name = "USE_DYN_VB", value = 1 },
        new() { id = CONFIG_COPY_TO_DYN_VB, name = "COPY_TO_DYN_VB", value = 1 },
    ];
}
