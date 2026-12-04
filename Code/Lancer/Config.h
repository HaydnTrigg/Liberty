#pragma once

#ifndef LANCER_CONFIG_H
#define LANCER_CONFIG_H

#include <Common/TString.h>

/*
 * Config.h
 *
 * The client's configuration (config.cpp): the display mode, the developer's
 * debug options and the game ini file's [Freelancer] data path, [Startup]
 * movie_file (three), [Data] gate_tunnels / jump_effect, plus the +Q and +X / -X
 * switches of the command line. WinMain calls ClientConfig::load with the
 * command line once, before the window is made.
 *
 * DisplayMode has the layout of RP9's RPBUFFERSINFO: cmn/RenderMgr.cpp hands
 * it to the render pipeline's create_buffers as one.
 */

struct CommandLine;

// The screen's mode: config.cpp's defaults, PerfOptions.ini's [Display]
// (size, color_bpp, depth_bpp) and the command line's options.
struct DisplayMode
{
	DisplayMode()
	{
		color_bpp = -1;
		depth_bpp = -1;
		stencil_bpp = 0;
		present_interval = 1;
		buffer_count = 2;
		unknown24 = true;
		fullscreen = false;
		refresh_rate = 60;
		adapter = -1;
		height = 0;
		width = 0;
	}

	// The command line's +F / -F (full screen), +W (a window), +B / -B
	// (unknown24) and +M<width>; true if there was one. (cmn/RenderMgr.cpp)
	bool parse(const CommandLine& command_line);

	int adapter;					// -1: the default one
	int refresh_rate;
	unsigned int width;
	unsigned int height;
	int color_bpp;					// -1: the desktop's
	int depth_bpp;					// -1: chosen by the pipeline
	int stencil_bpp;				// the fewest stencil bits (0)
	int present_interval;			// 0: immediate, 1 - 4: every n-th retrace (a window: nonzero waits for it)
	int buffer_count;				// the front and back buffers of a full screen flip chain (2)
	bool unknown24;					// the command line's +B / -B
	bool fullscreen;				// true once the game ini file is read
};

// The debug options (the values GetConfigOption reads), in the order of
// config.cpp's table; the names are the table's. A section heading has a
// value of its own.
enum ConfigOption
{
	CONFIG_OUTLINES,
	CONFIG_PHYS_WIRES,
	CONFIG_PHYS_SPHERES,
	CONFIG_SHIELDS,
	CONFIG_PHANTOMS,
	CONFIG_HOTSPOTS,
	CONFIG_INTERFACE,
	CONFIG_BUTTONS,
	CONFIG_TEXT,
	CONFIG_NEURONET,
	CONFIG_HUD,
	CONFIG_SHIP_WIRES,
	CONFIG_TARGET_WINDOW_LOCK,
	CONFIG_AUTO_OPEN_TARGET_WINDOW,
	CONFIG_DRAW_MOUSE,
	CONFIG_DISPLAY_SHIP_IDS,
	CONFIG_DISPLAY_INTERFACE_TIMING,
	CONFIG_DISPLAY_PLAYER_STATS,
	CONFIG_SWITCHING_TARGETS_CLEARS_MANEUVER,
	CONFIG_DRAW_TEXT_CONTROLS,
	CONFIG_DRAW_BUTTON_CONTROLS,
	CONFIG_DRAW_STATIC_CONTROLS,
	CONFIG_DRAW_SCROLL_BAR_CONTROLS,
	CONFIG_INVERSE_MOUSE,
	CONFIG_LIGHTING,
	CONFIG_BACKGROUND,
	CONFIG_STARS,
	CONFIG_OBJECTS,
	CONFIG_CHARACTERS,
	CONFIG_SHIPS,
	CONFIG_PROJECTILES,
	CONFIG_DEBRIS,
	CONFIG_SOLAR,
	CONFIG_ASTEROIDS,
	CONFIG_DYN_ASTEROIDS,
	CONFIG_PLANETS,
	CONFIG_SUN,
	CONFIG_EFFECTS,
	CONFIG_PARTICLES,
	CONFIG_NEBULA,
	CONFIG_SUN_EFFECTS,
	CONFIG_FLASHLIGHTS,
	CONFIG_TRADE_LANES,
	CONFIG_SHADOWS,
	CONFIG_ASTEROID_EXT,
	CONFIG_AUDIO,
	CONFIG_VOL_MUSIC,
	CONFIG_VOL_VOICE,
	CONFIG_VOL_SFX,
	CONFIG_VOL_INTERFACE,
	CONFIG_VOL_AMBIENCE,
	CONFIG_VOICE_PROFILE_OFFSET,
	CONFIG_PITCH_BEND_SOUNDS,
	CONFIG_PLAYER,
	CONFIG_AUTO_AIM,
	CONFIG_DISABLE_COLLIDE,
	CONFIG_SURFACE_HIT_EFFECTS,
	CONFIG_SPLASH_HIT_EFFECTS,
	CONFIG_MISC,
	CONFIG_AMBIENT,
	CONFIG_DETAIL_LEVELS,
	CONFIG_CHAR_PLACES,
	CONFIG_LIKE_PETAL,
	CONFIG_LIGHTS_DEBUG,
	CONFIG_ALCHEMY_LOD,
	CONFIG_COMM_LOG,
	CONFIG_ALCHEMY_DEBUG,
	CONFIG_BATCH_PARTICLES,
	CONFIG_USE_DYN_VB,
	CONFIG_COPY_TO_DYN_VB,

	CONFIG_OPTION_COUNT
};

// The configuration object (clientConfig).
struct ClientConfig
{
	// The defaults, then the game ini file, then the command line.
	void load(const CommandLine& command_line);

	DisplayMode display;
	int options[CONFIG_OPTION_COUNT];	// the debug options, by ConfigOption
	TString<260> ini_file;				// the game ini file's name
	TString<260> data_path;				// [Freelancer] data path
	TString<260> movie_files[3];		// [Startup] movie_file
	TString<260> gate_tunnels;			// [Data] gate_tunnels
	TString<260> jump_effect;			// [Data] jump_effect
	bool runInactive;					// a game in a window goes on, and is drawn, while the application is inactive (PerfOptions' run_in_background)
	bool skipMachineWarnings;			// the command line's +Q; PerfOptions.ini's [PerfVersion] SkipMachineWarnings
};

extern ClientConfig clientConfig;

// A debug option's value; 0 for an index out of range. (Defined by
// Interface/LoadingScreen.cpp.)
int GetConfigOption(int index);

// The +X / -X switch of the command line (ClientConfig::load sets it): the
// FPU's exceptions are switched on around the scene (Main_EnableFPExceptions).
extern bool commandLineX;

// The game's key under HKEY_CURRENT_USER (Product.h's text): the stored
// multiplayer logins (network/LoginList.cpp) and the layout of the intro's
// character and server tables are kept there.
extern const char* registryKey;

#endif // LANCER_CONFIG_H
