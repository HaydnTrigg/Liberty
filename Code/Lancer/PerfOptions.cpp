#include <Core/Immortal.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <list>
#include <memory>

#include <Common/Archetype.h>
#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <Common/RtcSlider.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>
#include <Shading/IMaterialLibrary.h>
#include <Shading/ITextureLibrary.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/ArchLod.h"
#include "cmn/CliArch.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "gf/ScriptSequence.h"
#include "space/Solar.h"

/*
 * PerfOptions.cpp
 *
 * The list of every option of the client and PerfOptions.ini in the user's
 * data directory: [PerfVersion] (the file's version, SkipMachineWarnings),
 * [PerfCount] (the number of options written), [PerfOptions] (one value per
 * option, by name) and [Display] (the screen's size and depths). Also the
 * options of this unit: the material library's global options, the level of
 * detail, environment maps, texture detail, the sound options, the volumes
 * and the interface's switches; the values of the enumerated options are kept
 * in a table (GetEnumOption).
 *
 * The options of other units register themselves while the static objects
 * are made, in the order of the units, so the list is made on its first use.
 * It owns the options. The file lists them in the list's order.
 */

using namespace PerfOptions;

namespace
{
	// The version of PerfOptions.ini this client writes; the values of older
	// files are not used.
	const float PERF_VERSION = 5.0f;

	// The values of the enumerated options (EnumOption<N>; Load resets them).
	float enumValues[NUM_ENUM_OPTIONS];

	// The options of this unit that only keep their value.
	int generalGraphics = -1;
	bool enableTooltips = true;
	bool enableRollover = true;
	int maxSubmittedSounds = 32;
	bool advancedGraphics = false;
	int defaultGraphics = 0;
	bool cockpit = false;
	bool autohideManeuverBar = false;

	typedef std::list<std::unique_ptr<CallbackClass>> CallbackList;

	// Made on its first use: other units add their options while the static
	// objects are made.
	CallbackList& GetCallbacks()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<CallbackList> callbacksStorage;
		static CallbackList& callbacks = callbacksStorage;
		return callbacks;
	}

	// The file in the user's data directory.
	void GetPath(char* path, const char* file)
	{
		char dir[MAX_PATH];
		GetUserDataPath(dir);
		_makepath(path, NULL, dir, file, NULL);
	}

	void SetEnableTooltips(float value)
	{
		enableTooltips = value > 0.5;
	}

	void SetEnableRollover(float value)
	{
		enableRollover = value > 0.5;
	}

	void SetCockpit(float value)
	{
		cockpit = value > 0.5;
	}

	// A game in a window goes on, and is drawn, while the application is
	// inactive (ClientConfig::runInactive).
	void SetRunInBackground(float value)
	{
		clientConfig.runInactive = value > 0.5;
	}

	// The option starts on: a PerfOptions.ini without it (an older one) keeps
	// that.
	CallbackClass* MakeRunInBackgroundOption()
	{
		CallbackClass* option = new CallbackClass("run_in_background", SetRunInBackground);
		option->value = 1.0f;
		return option;
	}

	void SetAutohideManeuverBar(float value)
	{
		autohideManeuverBar = value > 0.5;
	}

	void SetMaxSubmittedSounds(float value)
	{
		maxSubmittedSounds = static_cast<int>(value * 100.0f + 0.5f);
	}

	void SetGeneralGraphics(float value)
	{
		generalGraphics = static_cast<int>(value);
	}

	void SetAdvancedGraphics(float value)
	{
		advancedGraphics = value != 0.0;
	}

	void SetDefaultGraphics(float value)
	{
		defaultGraphics = static_cast<int>(value);
	}
}

float PerfOptions::GetEnumOption(EnumOptionType type)
{
	return enumValues[type];
}

void PerfOptions::AddCallback(CallbackClass* callback, int ids_name, int ids_info)
{
	GetCallbacks().emplace_back(callback);
	if (ids_name)
	{
		callback->ids_name = ids_name;
	}
	if (ids_info)
	{
		callback->ids_info = ids_info;
	}
}

CallbackClass* PerfOptions::FindCallback(const char* name)
{
	for (const std::unique_ptr<CallbackClass>& callback : GetCallbacks())
	{
		if (strcmp(name, callback->name) == 0)
		{
			return callback.get();
		}
	}
	return nullptr;
}

CallbackClass* PerfOptions::FindCallback(int ids_name)
{
	for (const std::unique_ptr<CallbackClass>& callback : GetCallbacks())
	{
		if (ids_name == callback->ids_name)
		{
			return callback.get();
		}
	}
	return nullptr;
}

int PerfOptions::GetMaxSubmittedSounds()
{
	return maxSubmittedSounds;
}

bool PerfOptions::Load(const char* file, DisplayMode* display)
{
	char path[MAX_PATH];
	GetPath(path, file);

	memset(enumValues, 0, sizeof(enumValues));

	bool upToDate = false;
	int count = 0;
	int read = 0;
	INI_Reader ini;
	if (!ini.open(path, false))
	{
		return false;
	}

	while (ini.read_header())
	{
		if (ini.is_header("PerfVersion"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("version"))
				{
					upToDate = ini.get_value_float(0) >= PERF_VERSION;
				}
				else if (ini.is_value("SkipMachineWarnings"))
				{
					clientConfig.skipMachineWarnings = ini.get_value_bool(0);
				}
			}
		}
		else if (ini.is_header("PerfCount"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("count"))
				{
					count = static_cast<int>(ini.get_value_float(0));
				}
			}
		}
		else if (ini.is_header("PerfOptions"))
		{
			// An old file: the rest of it is not read.
			if (!upToDate)
			{
				break;
			}
			while (ini.read_value() && upToDate)
			{
				CallbackClass* callback = FindCallback(ini.get_name_ptr());
				if (callback)
				{
					const float value = ini.get_value_float(0);
					read++;
					if (value >= 0.0)
					{
						callback->set_value(value);
					}
					else
					{
						upToDate = false;
					}
				}
			}
		}
		else if (ini.is_header("Display") && display)
		{
			while (ini.read_value())
			{
				if (ini.is_value("size"))
				{
					display->width = ini.get_value_int(0);
					display->height = ini.get_value_int(1);
				}
				else if (ini.is_value("color_bpp"))
				{
					display->color_bpp = ini.get_value_int(0);
				}
				else if (ini.is_value("depth_bpp"))
				{
					display->depth_bpp = ini.get_value_int(0);
				}
			}
		}
	}
	if (read != count)
	{
		upToDate = false;
	}
	ini.close();
	if (upToDate)
	{
		ApplyAll();
	}
	return upToDate;
}

void PerfOptions::Save(const char* file)
{
	char path[MAX_PATH];
	GetPath(path, file);
	FILE* f = fopen(path, "w");
	if (f == nullptr)
	{
		return;
	}

	const CallbackList& list = GetCallbacks();
	fprintf(f, "[PerfVersion]\nversion=%g\n", PERF_VERSION);
	fprintf(f, "SkipMachineWarnings=%s\n\n", clientConfig.skipMachineWarnings ? "TRUE" : "FALSE");
	fprintf(f, "[PerfCount]\ncount=%g\n\n", static_cast<double>(list.size()));
	fprintf(f, "[PerfOptions]\n");
	for (const std::unique_ptr<CallbackClass>& callback : list)
	{
		const float value = callback->applied;
		if (value >= 0.0f)
		{
			fprintf(f, "%s = %.2f\n", callback->name, value);
		}
	}
	fprintf(f, "\n[Display]\n");
	fprintf(f, "size= %d, %d\n", clientConfig.display.width, clientConfig.display.height);
	fprintf(f, "color_bpp= %d\n", clientConfig.display.color_bpp);
	fprintf(f, "depth_bpp= %d\n", clientConfig.display.depth_bpp);
	fclose(f);
}

void PerfOptions::Shutdown()
{
	GetCallbacks().clear();
}

void PerfOptions::ApplyAll()
{
	for (const std::unique_ptr<CallbackClass>& callback : GetCallbacks())
	{
		callback->update();
	}
}

namespace PerfOptions
{
	// An enumerated option: the value applied is kept in the table at N
	// (GetEnumOption).
	template <int N>
	struct EnumOption : public CallbackClass
	{
		EnumOption(const char* name) : CallbackClass(name)
		{
		}

		void apply(float v) override
		{
			enumValues[N] = v;
		}
	};
}

namespace
{
	// A global option of the material library: on above 0.999.
	struct MaterialCallback : public CallbackClass
	{
		MaterialCallback(const char* name, U32 option) : CallbackClass(name), option(option)
		{
		}

		void apply(float v) override
		{
			if (DALib::MaterialLib)
			{
				const DWORD on = v > 0.999;
				DALib::MaterialLib->set_global_option(option, &on);
				DALib::MaterialLib->update_library(0, 0.0f);
			}
		}

		U32 option;
	};

	// The level of detail of the archetypes (cmn/ArchLod) and of the solars:
	// below 0.75 the archetypes start at their MinSpecLOD and the switch
	// distances are scaled by 0.5 - 1, above it by 1 - 2.
	struct LODPerf : public CallbackClass, public Archetype::ArchEnumerator
	{
		LODPerf() : CallbackClass("level_of_detail")
		{
		}

		// The client object of every archetype takes the new switch
		// distances.
		bool enumerate(Archetype::Root* arch) override
		{
			if (arch->cliObj)
			{
				static_cast<Archetype::CliRoot*>(arch->cliObj)->ApplyLods(nullptr);
			}
			return true;
		}

		void apply(float v) override
		{
			const bool minSpecLod = v < 0.75;
			float lodScale;
			if (!minSpecLod)
			{
				lodScale = static_cast<float>((v - 0.75) * 4.0 + 1.0);
			}
			else
			{
				lodScale = static_cast<float>(v / 0.75) * 0.5f + 0.5f;
			}
			ArchLod_SetOptions(minSpecLod, lodScale);
			Archetype::EnumSimples(this);
			Archetype::EnumShips(this);
			Archetype::EnumEquipment(this);
			Archetype::EnumSolars(this);
			Solar_SetLodScale(lodScale);
		}
	};

	// Environment maps: only where the device has cube maps.
	struct EnvironmentMapCallback : public EnumOption<USE_ENVIRONMENT_MAPS>
	{
		EnvironmentMapCallback() : EnumOption<USE_ENVIRONMENT_MAPS>("use_environment_maps")
		{
		}

		void apply(float v) override
		{
			U32 cubemaps = 0;
			if (v > 0.0f && DALib::Pipeline)
			{
				DALib::Pipeline->query_device_ability(RP_A_TEXTURE_CUBEMAPS, &cubemaps);
			}
			enumValues[USE_ENVIRONMENT_MAPS] = cubemaps ? v : 0.0f;
		}
	};

	// Texture detail: the material library's detail textures (above 0.4) and
	// emissive textures (above 0.3), 32-bit textures (above 0.5); the high
	// detail textures (above 0.6) not on devices whose third ability word is
	// below 0x01100000 (the vertex shader version, as far as is known). The
	// texture library's LOD minimum is 0 with high detail textures, 128
	// without.
	struct TextureDetailCallback : public EnumOption<HIGH_DETAIL_TEXTURES>
	{
		TextureDetailCallback() : EnumOption<HIGH_DETAIL_TEXTURES>("high_detail_textures")
		{
		}

		void apply(float v) override
		{
			bool oldDevice = false;
			U32 ability = 0;
			if (DALib::Pipeline->query_device_ability(RP_A_ABILITY3, &ability) >= GR_OK)
			{
				oldDevice = (ability & 0xFFF00000) < 0x01100000;
			}
			const bool highDetail = v > 0.6 && !oldDevice;
			const bool allow32Bit = v > 0.5;
			const bool detailTextures = v > 0.4;
			const bool emissiveTextures = v > 0.3;
			if (DALib::MaterialLib)
			{
				DWORD value = detailTextures;
				DALib::MaterialLib->set_global_option(GLOBAL_OPTION_DETAIL_TEXTURE, &value);
				value = emissiveTextures;
				DALib::MaterialLib->set_global_option(GLOBAL_OPTION_EMISSIVE_TEXTURE, &value);
				DALib::MaterialLib->update_library(0, 0.0f);
			}
			if (DALib::TextureLib)
			{
				DALib::TextureLib->set_library_state(ITL_STATE_TEXTURE_LOD_LOAD_MIN, highDetail ? 0 : 0x80);
			}
			EnumOption<HIGH_DETAIL_TEXTURES>::apply(highDetail ? 1.0f : 0.0f);
			if (DALib::Pipeline)
			{
				DALib::Pipeline->set_pipeline_state(RP_TEXTURE_ALLOW_32BIT, allow32Bit);
			}
		}
	};

	// The sounds' level of detail: 0 (value 1) to 2 (value 0).
	struct SoundLODLevel : public EnumOption<SOUND_LEVEL_OF_DETAIL>
	{
		SoundLODLevel() : EnumOption<SOUND_LEVEL_OF_DETAIL>("sound_level_of_detail")
		{
		}

		void apply(float v) override
		{
			enumValues[SOUND_LEVEL_OF_DETAIL] = v;
			SoundArch_SetLodLevel(static_cast<int>(floor((1.0f - v) * 2)));
		}
	};

	// The registrars, in the order the options are listed (and written).
	Registrar atmosphereMaterialOption(new MaterialCallback("AtmosphereMaterialConfig", GLOBAL_OPTION_ATMOSPHERE), 1481);
	Registrar hudAnimMaterialOption(new MaterialCallback("HUDAnimConfig", GLOBAL_OPTION_HUD_ANIMATION), 1630);
	Registrar levelOfDetailOption(new LODPerf, 1493);
	Registrar environmentMapOption(new EnvironmentMapCallback, 1623);
	Registrar textureDetailOption(new TextureDetailCallback, 1624);
	Registrar soundMaxDistScaleOption(new EnumOption<SOUND_MAX_DIST_SCALE>("sound_max_dist_scale"), 1914);
	Registrar soundLODLevelOption(new SoundLODLevel, 1915);
	Registrar use3DSoundsOption(new EnumOption<USE_3D_SOUNDS>("USE_3D_SOUNDS"), 1918);
	Registrar audioMusicOption(new CallbackClass("audio_music", Sound_SetMusicVolume), 1337);
	Registrar audioAmbientOption(new CallbackClass("audio_ambient", Sound_SetAmbientVolume), 1412);
	Registrar audioSfxOption(new CallbackClass("audio_sfx", Sound_SetSfxVolume), 1336);
	Registrar audioInterfaceOption(new CallbackClass("audio_interface", Sound_SetInterfaceVolume), 1411);
	Registrar audioVoiceOption(new CallbackClass("audio_voice", Sound_SetVoiceVolume), 1409);
	Registrar rtcPerformanceOption(new CallbackClass("rtc_performance", RtcSlider::set_slider), 1622);
	Registrar generalGraphicsOption(new CallbackClass("general_graphics", SetGeneralGraphics));
	Registrar advancedGraphicsOption(new CallbackClass("advanced_graphics", SetAdvancedGraphics));
	Registrar defaultGraphicsOption(new CallbackClass("default_graphics", SetDefaultGraphics));
	Registrar skipTransitionScriptsOption(new CallbackClass("skip_transition_scripts", ScriptSequence_SetTransitions), 1495);
	Registrar enableTooltipsOption(new CallbackClass("enable_tooltips", SetEnableTooltips), 1400);
	Registrar enableRolloverOption(new CallbackClass("enable_rollover", SetEnableRollover), 1401);
	Registrar cockpitOption(new CallbackClass("cockpit", SetCockpit), 1498);
	Registrar useDynamicCommHeadOption(new EnumOption<USE_DYNAMIC_COMM_HEAD>("USE_DYNAMIC_COMM_HEAD"), 1585);
	Registrar difficultyScaleOption(new EnumOption<DIFFICULTY_SCALE>("DIFFICULTY_SCALE"), 1407);
	Registrar autohideManeuverBarOption(new CallbackClass("autohide_maneuver_bar", SetAutohideManeuverBar), 1555);
	Registrar maxSubmittedSoundsOption(new CallbackClass("max_submitted_sounds", SetMaxSubmittedSounds), 1671);
	Registrar runInBackgroundOption(MakeRunInBackgroundOption(), IDS_RUN_IN_BACKGROUND);
}
