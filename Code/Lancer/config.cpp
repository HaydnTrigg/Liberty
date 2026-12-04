#include <ctype.h>

#include <Common/INI_Reader.h>
#include <DACOM/FDump.h>

#include "Config.h"
#include "Main.h"
#include "Product.h"

/*
 * config.cpp
 *
 * The client's configuration: the display mode's defaults, the developer's
 * debug options (a table of section headings and items with their defaults;
 * GetConfigOption reads the values), the game ini file's [Freelancer] data
 * path, [Startup] movie files and [Data] gate tunnels and jump effect, and
 * the command line's +Q and +X / -X switches. The section of the client's
 * settings and the ini file are Product.h's names.
 */

ClientConfig clientConfig;

const char* registryKey = PRODUCT_REGISTRY_KEY;

namespace
{
	// A debug option and its default. A section heading (in brackets) has a
	// value of its own.
	struct DebugOption
	{
		ConfigOption id;
		const char* name;
		int value;
	};

	const DebugOption debugOptions[] =
	{
		{ CONFIG_OUTLINES, "[OUTLINES]", 0 },
		{ CONFIG_PHYS_WIRES, "PHYS WIRES", 0 },
		{ CONFIG_PHYS_SPHERES, "PHYS SPHERES", 0 },
		{ CONFIG_SHIELDS, "SHIELDS", 0 },
		{ CONFIG_PHANTOMS, "PHANTOMS", 0 },
		{ CONFIG_HOTSPOTS, "HOTSPOTS", 0 },
		{ CONFIG_INTERFACE, "[INTERFACE]", 1 },
		{ CONFIG_BUTTONS, "BUTTONS", 0 },
		{ CONFIG_TEXT, "TEXT", 1 },
		{ CONFIG_NEURONET, "NEURONET", 2 },
		{ CONFIG_HUD, "HUD", 1 },
		{ CONFIG_TARGET_WINDOW_LOCK, "TARGET WINDOW LOCK", 0 },
		{ CONFIG_AUTO_OPEN_TARGET_WINDOW, "AUTO OPEN TARGET WINDOW", 1 },
		{ CONFIG_DRAW_MOUSE, "DRAW MOUSE", 1 },
		{ CONFIG_DISPLAY_SHIP_IDS, "DISPLAY SHIP IDS", 0 },
		{ CONFIG_DISPLAY_INTERFACE_TIMING, "DISPLAY INTERFACE TIMING", 0 },
		{ CONFIG_DISPLAY_PLAYER_STATS, "DISPLAY PLAYER STATS", 0 },
		{ CONFIG_SWITCHING_TARGETS_CLEARS_MANEUVER, "SWITCHING TARGETS CLEARS MANEUVER", 1 },
		{ CONFIG_SHIP_WIRES, "SHIP WIRES", 1 },
		{ CONFIG_DRAW_TEXT_CONTROLS, "DRAW TEXT CONTROLS", 1 },
		{ CONFIG_DRAW_BUTTON_CONTROLS, "DRAW BUTTON CONTROLS", 1 },
		{ CONFIG_DRAW_STATIC_CONTROLS, "DRAW STATIC CONTROLS", 1 },
		{ CONFIG_DRAW_SCROLL_BAR_CONTROLS, "DRAW SCROLL BAR CONTROLS", 1 },
		{ CONFIG_INVERSE_MOUSE, "INVERSE MOUSE", 0 },
		{ CONFIG_LIGHTING, "LIGHTING", 2 },
		{ CONFIG_BACKGROUND, "[BACKGROUND]", 1 },
		{ CONFIG_STARS, "STARS", 1 },
		{ CONFIG_OBJECTS, "[OBJECTS]", 1 },
		{ CONFIG_CHARACTERS, "CHARACTERS", 1 },
		{ CONFIG_SHIPS, "SHIPS", 1 },
		{ CONFIG_PROJECTILES, "PROJECTILES", 1 },
		{ CONFIG_DEBRIS, "DEBRIS", 1 },
		{ CONFIG_SOLAR, "SOLAR", 1 },
		{ CONFIG_ASTEROIDS, "ASTEROIDS", 1 },
		{ CONFIG_DYN_ASTEROIDS, "DYN_ASTEROIDS", 1 },
		{ CONFIG_PLANETS, "PLANETS", 1 },
		{ CONFIG_SUN, "SUN", 1 },
		{ CONFIG_EFFECTS, "[EFFECTS]", 1 },
		{ CONFIG_PARTICLES, "PARTICLES", 1 },
		{ CONFIG_NEBULA, "NEBULA", 1 },
		{ CONFIG_SUN_EFFECTS, "SUN_EFFECTS", 1 },
		{ CONFIG_FLASHLIGHTS, "FLASHLIGHTS", 1 },
		{ CONFIG_TRADE_LANES, "TRADE_LANES", 1 },
		{ CONFIG_SHADOWS, "SHADOWS", 1 },
		{ CONFIG_ASTEROID_EXT, "ASTEROID_EXT", 2 },
		{ CONFIG_AUDIO, "[AUDIO]", 1 },
		{ CONFIG_VOL_MUSIC, "VOL_MUSIC", 0 },
		{ CONFIG_VOL_VOICE, "VOL_VOICE", 0 },
		{ CONFIG_VOL_SFX, "VOL_SFX", 0 },
		{ CONFIG_VOL_INTERFACE, "VOL_INTERFACE", 0 },
		{ CONFIG_VOL_AMBIENCE, "VOL_AMBIENCE", 0 },
		{ CONFIG_VOICE_PROFILE_OFFSET, "VOICE PROFILE OFFSET", 0 },
		{ CONFIG_PITCH_BEND_SOUNDS, "PITCH_BEND_SOUNDS", 1 },
		{ CONFIG_PLAYER, "[PLAYER]", 0 },
		{ CONFIG_AUTO_AIM, "AUTO_AIM", 0 },
		{ CONFIG_DISABLE_COLLIDE, "DISABLE_COLLIDE", 0 },
		{ CONFIG_SURFACE_HIT_EFFECTS, "SURFACE_HIT_EFFECTS", 1 },
		{ CONFIG_SPLASH_HIT_EFFECTS, "SPLASH_HIT_EFFECTS", 0 },
		{ CONFIG_MISC, "[MISC]", 0 },
		{ CONFIG_AMBIENT, "AMBIENT", 0 },
		{ CONFIG_DETAIL_LEVELS, "DETAIL_LEVELS", 0 },
		{ CONFIG_CHAR_PLACES, "CHAR_PLACES", 0 },
		{ CONFIG_LIKE_PETAL, "LIKE_PETAL", 0 },
		{ CONFIG_LIGHTS_DEBUG, "LIGHTS_DEBUG", 0 },
		{ CONFIG_ALCHEMY_LOD, "ALCHEMY_LOD", 1 },
		{ CONFIG_COMM_LOG, "COMM_LOG", 0 },
		{ CONFIG_ALCHEMY_DEBUG, "[ALCHEMY_DEBUG]", 1 },
		{ CONFIG_BATCH_PARTICLES, "BATCH_PARTICLES", 0 },
		{ CONFIG_USE_DYN_VB, "USE_DYN_VB", 1 },
		{ CONFIG_COPY_TO_DYN_VB, "COPY_TO_DYN_VB", 1 },
	};
}

void ClientConfig::load(const CommandLine& command_line)
{
	for (const DebugOption& option : debugOptions)
	{
		options[option.id] = option.value;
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
	INI_Reader ini;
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
						movie_files[movies++] = ini.get_value_string();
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
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), PRODUCT_CONFIG_ERROR, __FILE__, __LINE__,
			static_cast<const char*>(ini_file));
	}

	for (unsigned int i = 0; i < command_line.count; i++)
	{
		const char* word = command_line.words[i];
		if (word[0] != '+' && word[0] != '-')
		{
			continue;
		}

		const bool on = word[0] != '-';
		switch (toupper(word[1]))
		{
		case 'Q':
			skipMachineWarnings = true;
			break;
		case 'X':
			commandLineX = on;
			break;
		}
	}
}
