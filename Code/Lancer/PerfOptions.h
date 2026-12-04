#pragma once

#ifndef LANCER_PERFOPTIONS_H
#define LANCER_PERFOPTIONS_H

/*
 * PerfOptions.h
 *
 * The client's options (PerfOptions.ini in the user's data directory). Every
 * option is a PerfOptions::CallbackClass in one list: its name (the key in
 * [PerfOptions]), the string ids the options pages show, the value read or
 * set by the interface and the value last applied. A unit with options
 * registers each one while the static objects are made, with a file-static
 * PerfOptions::Registrar; the options pages find them by name or string id,
 * set the value and apply it. The class names CallbackClass and EnumOption<N>
 * (the unit's enumerated options) are the original ones.
 */

struct DisplayMode;

namespace PerfOptions
{
	// The values of the enumerated options (GetEnumOption). The last three are
	// the names their options are saved under; the others are named after
	// their options' keys.
	enum EnumOptionType
	{
		USE_ENVIRONMENT_MAPS,		// use_environment_maps
		HIGH_DETAIL_TEXTURES,		// high_detail_textures
		SOUND_MAX_DIST_SCALE,		// sound_max_dist_scale
		SOUND_LEVEL_OF_DETAIL,		// sound_level_of_detail
		USE_3D_SOUNDS,
		USE_DYNAMIC_COMM_HEAD,
		DIFFICULTY_SCALE,
		NUM_ENUM_OPTIONS
	};

	typedef void (*Callback)(float value);

	// Liberty's run_in_background option (on by default): its name and tool
	// tip (string resources); the video page offers it after the file's rows.
	inline constexpr int IDS_RUN_IN_BACKGROUND = 1695;
	inline constexpr int IDS_RUN_IN_BACKGROUND_INFO = 1696;

	// One option.
	struct CallbackClass
	{
		CallbackClass(const char* name, Callback callback = nullptr)
			: name(name), ids_name(0), ids_info(0), value(0.0f), applied(-1.0f), callback(callback)
		{
		}

		// A new value, before it is applied.
		virtual void set(float v)
		{
		}

		// Applies a value (the base class calls the callback).
		virtual void apply(float v)
		{
			if (callback)
			{
				callback(v);
			}
		}

		// Virtual: the list deletes the options through this class.
		virtual ~CallbackClass()
		{
		}

		// A new value (the reader, the options pages).
		void set_value(float v)
		{
			value = v;
			set(v);
		}

		// Applies the value if it changed since it was applied last.
		void update()
		{
			if (applied != value)
			{
				applied = value;
				apply(applied);
			}
		}

		const char* name;			// the key in PerfOptions.ini
		int ids_name;				// string id (FindCallback; the options pages)
		int ids_info;				// string id
		float value;				// the value read / set
		float applied;				// the value applied last (-1: none; written to PerfOptions.ini)
		Callback callback;			// applies the value (CallbackClass::apply)
	};

	float GetEnumOption(EnumOptionType type);

	// Adds an option to the list, which owns it from then on; string ids that
	// are not 0 replace the option's.
	void AddCallback(CallbackClass* callback, int ids_name = 0, int ids_info = 0);

	// The option of a name / of a string id (null: none).
	CallbackClass* FindCallback(const char* name);
	CallbackClass* FindCallback(int ids_name);

	// The max_submitted_sounds option: the number of sounds the sound manager
	// is given.
	int GetMaxSubmittedSounds();

	// Reads PerfOptions.ini. The values are used (and applied) only if the
	// file is of this version, has a value for every option it counts and no
	// negative one; false otherwise (the options keep their defaults).
	// [Display] goes to 'display' (if not null) in every case.
	bool Load(const char* file, DisplayMode* display);

	// Writes PerfOptions.ini: the values applied last, the configuration's
	// display mode.
	void Save(const char* file);

	// Deletes every option.
	void Shutdown();

	// Applies the options whose values changed.
	void ApplyAll();

	// Registers an option while the static objects are made: a unit defines
	// one file-static Registrar per option,
	//
	//     static PerfOptions::Registrar gammaOption(new GammaCallback);
	//
	// (the list is made on its first use, so the order of the units does not
	// matter).
	struct Registrar
	{
		Registrar(CallbackClass* callback, int ids_name = 0, int ids_info = 0)
		{
			AddCallback(callback, ids_name, ids_info);
		}
	};
}

#endif // LANCER_PERFOPTIONS_H
