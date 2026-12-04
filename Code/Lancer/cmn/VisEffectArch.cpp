#include <string.h>

#include <map>

#include <Alchemy/IAlchemy.h>
#include <Common/INI_Reader.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RendComp/ICamera.h>

#include "cmn/VisEffectArch.h"
#include "space/EffectTypes.h"

/*
 * cmn/VisEffectArch.cpp
 *
 * The [VisEffect] sections, kept by nickname; an effect loads its .ale
 * library and its texture libraries at its first reference. The
 * [EffectLOD] sections give the effect types' levels of detail; the beams'
 * sections are kept by nickname as well.
 */

namespace
{
	// The nicknames are cached strings: one pointer per text.
	struct CacheStringLess
	{
		bool operator()(const CacheString& a, const CacheString& b) const
		{
			return a.value < b.value;
		}
	};

	std::map<CacheString, VisEffectArch, CacheStringLess> effects;
	std::map<CacheString, VisBeamArch, CacheStringLess> beams;

	// [EffectLOD]: the screen sizes of one LOD type.
	struct EffectLOD
	{
		// The scale of an effect of this radius at that distance (0 - 1, by
		// its size on the screen between the two LOD sizes); false when it is
		// smaller than min_screen_size.
		bool get_scale(ICamera* camera, float distance, float radius, float* scale) const
		{
			if (distance < 1e-5)
			{
				*scale = 1.0f;
				return true;
			}

			const float size = camera->get_hpc() * camera->get_znear() * (radius / distance);
			const bool visible = size > min_screen_size;
			if (!visible)
			{
				*scale = 0.0f;
			}
			else
			{
				const float t = (size - min_lod_screen_size) / (max_lod_screen_size - min_lod_screen_size);
				*scale = t > 1.0f ? 1.0f : t < 0.0f ? 0.0f : t;
			}
			return visible;
		}

		float max_lod_screen_size = -1.0f;	// max_lod_screen_size
		float min_lod_screen_size = -1.0f;	// min_lod_screen_size
		float min_screen_size = -1.0f;		// min_screen_size
	};

	// By EffectLodType.
	EffectLOD lods[EFT_LOD_NUM_TYPES];

	bool started = false;
}

bool VisEffectArch_ReadLod(INI_Reader& ini)
{
	if (!ini.read_value() || !ini.is_value("type"))
	{
		return false;
	}

	static const char* const names[EFT_LOD_NUM_TYPES] = { "none", "lod_type_trail", "lod_type_weapon", "lod_type_small",
		"lod_type_medium", "lod_type_large", "lod_type_small_distant" };

	const char* type = ini.get_value_string();
	EffectLOD* lod = nullptr;
	for (int i = EFT_LOD_TRAIL; i < EFT_LOD_NUM_TYPES; i++)
	{
		if (_stricmp(type, names[i]) == 0)
		{
			lod = &lods[i];
			break;
		}
	}

	if (lod == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: invalid LOD type (%s)", __FILE__, __LINE__, type);
		ini.log_link("");
		return false;
	}

	while (ini.read_value())
	{
		if (ini.is_value("max_lod_screen_size"))
		{
			lod->max_lod_screen_size = ini.get_value_float(0);
		}
		else if (ini.is_value("min_lod_screen_size"))
		{
			lod->min_lod_screen_size = ini.get_value_float(0);
		}
		else if (ini.is_value("min_screen_size"))
		{
			lod->min_screen_size = ini.get_value_float(0);
		}
	}
	return true;
}

bool VisEffectArch_Read(INI_Reader& ini)
{
	VisEffectArch* arch = nullptr;

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			const CacheString nickname(ini.get_value_string());
			arch = &effects[nickname];
			arch->nickname = nickname;
		}
		else if (arch != nullptr)
		{
			arch->read(ini);
		}
	}

	return arch != nullptr;
}

bool VisEffectArch_GetLodScale(int effect_type, ICamera* camera, float distance, float* scale)
{
	const EffectTypeInfo* info = EffectType_GetInfo(effect_type);
	if (info != nullptr && info->lod_type > EFT_LOD_NONE && info->lod_type < EFT_LOD_NUM_TYPES)
	{
		return lods[info->lod_type].get_scale(camera, distance, info->radius, scale);
	}

	*scale = 1.0f;
	return true;
}

VisEffectArch* VisEffectArch_Find(const CacheString& nickname)
{
	auto it = effects.find(nickname);
	return it != effects.end() ? &it->second : nullptr;
}

VisEffectArch::~VisEffectArch()
{
	if (references > 0)
	{
		unload();
	}
}

bool VisEffectArch::read(INI_Reader& ini)
{
	if (ini.is_value("effect_crc"))
	{
		effect_crc = ini.get_value_int(0);
	}
	else if (ini.is_value("has_alpha"))
	{
		has_alpha = ini.get_bool(0);
	}
	else if (ini.is_value("alchemy"))
	{
		alchemy = UniqueCacheString(ini.get_value_string());
	}
	else if (ini.is_value("textures"))
	{
		textures.push_back(UniqueCacheString(ini.get_value_string()));
	}
	else
	{
		return false;
	}
	return true;
}

bool VisEffectArch::AddRef()
{
	bool loaded = false;

	if (references <= 0)
	{
		if (materials.size() != textures.size())
		{
			release_textures();
			load_textures();
		}

		if (*alchemy.value != 0)
		{
			library = ALELib::Load(alchemy);
			loaded = library != -1;
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "[VisEffect]: Missing ale file name!");
		}
	}

	references++;
	return loaded;
}

bool VisEffectArch::Release()
{
	if (--references == 0)
	{
		unload();
		return true;
	}
	return false;
}

bool VisEffectArch::load_textures()
{
	bool loaded = false;

	auto it = textures.begin();
	while (it != textures.end())
	{
		MaterialLibEntry* lib = MaterialLib_Load(*it, true, -1);
		loaded = lib != nullptr;
		if (loaded)
		{
			materials.push_back(lib);
			++it;
		}
		else
		{
			// As shipped: the message names the effect "temp".
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: [VisEffect] %s: Failed to load texture library: %s.  Removing from txm list.",
				__FILE__, __LINE__, "temp", static_cast<const char*>(*it));
			it = textures.erase(it);
		}
	}

	return loaded;
}

void VisEffectArch_Startup()
{
	if (!started)
	{
		started = true;
		if (DALib::FxRuntime != nullptr)
		{
			DALib::FxRuntime->set_secondary(DALib::Alchemy);
			DALib::FxRuntime->set_node_library(DALib::Alchemy);
			DALib::FxRuntime->set_effect_library(DALib::FxEffectLibrary);
		}
	}
}

void VisEffectArch_Shutdown()
{
	if (DALib::Alchemy != nullptr)
	{
		DALib::Alchemy->clear_nodes();
	}
	if (DALib::FxEffectLibrary != nullptr)
	{
		DALib::FxEffectLibrary->Shutdown();
	}
	started = false;
}

VisBeamArch::VisBeamArch() : head_texture(0), trail_texture(0), tip_color(1.0f, 1.0f, 1.0f), tail_color(1.0f, 1.0f, 1.0f),
	core_color(1.0f, 1.0f, 1.0f), sec_core_color(1.0f, 1.0f, 1.0f), outter_color(1.0f, 1.0f, 1.0f),
	sec_outter_color(1.0f, 1.0f, 1.0f), head_brightness(1.0f), trail_brightness(1.0f), tip_length(1.0f), tail_length(1.0f),
	core_length(1.0f), core_width(1.0f), sec_core_width(1.0f), head_width(1.0f), flash_size(1.0f), unknown7C(1.0f)
{
}

bool VisBeamArch::read(INI_Reader& ini)
{
	if (ini.is_value("tip_color"))
	{
		tip_color = ini.get_vector() / 255.0f;
	}
	else if (ini.is_value("tail_color"))
	{
		tail_color = ini.get_vector() / 255.0f;
	}
	else if (ini.is_value("core_color"))
	{
		core_color = ini.get_vector() / 255.0f;
	}
	else if (ini.is_value("sec_core_color"))
	{
		sec_core_color = ini.get_vector() / 255.0f;
	}
	else if (ini.is_value("outter_color"))
	{
		outter_color = ini.get_vector() / 255.0f;
	}
	else if (ini.is_value("sec_outter_color"))
	{
		sec_outter_color = ini.get_vector() / 255.0f;
	}
	else if (ini.is_value("tip_length"))
	{
		tip_length = ini.get_value_float(0);
	}
	else if (ini.is_value("tail_length"))
	{
		tail_length = ini.get_value_float(0);
	}
	else if (ini.is_value("core_length"))
	{
		core_length = ini.get_value_float(0);
	}
	else if (ini.is_value("core_width"))
	{
		core_width = ini.get_value_float(0);
	}
	else if (ini.is_value("sec_core_width"))
	{
		sec_core_width = ini.get_value_float(0);
	}
	else if (ini.is_value("head_brightness"))
	{
		head_brightness = ini.get_value_float(0);
	}
	else if (ini.is_value("trail_brightness"))
	{
		trail_brightness = ini.get_value_float(0);
	}
	else if (ini.is_value("flash_size"))
	{
		flash_size = ini.get_value_float(0);
	}
	else if (ini.is_value("head_width"))
	{
		head_width = ini.get_value_float(0);
	}
	else if (ini.is_value("head_texture"))
	{
		// "star" (or anything else) 0, "ball" 1.
		head_texture = strcmp(ini.get_value_string(), "ball") == 0 ? 1 : 0;
	}
	else if (ini.is_value("trail_texture"))
	{
		// "wide" (or anything else) 0, "thin" 1.
		trail_texture = strcmp(ini.get_value_string(), "thin") == 0 ? 1 : 0;
	}
	else
	{
		return false;
	}
	return true;
}

bool VisBeamArch_Read(INI_Reader& ini)
{
	VisBeamArch* beam = nullptr;

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			const CacheString nickname(ini.get_value_string());
			beam = &beams[nickname];
			beam->nickname = nickname;
			if (ini.is_header("BeamSpear"))
			{
				beam->type = 0;
			}
			else if (ini.is_header("BeamBolt"))
			{
				beam->type = 1;
			}
		}
		else if (beam != nullptr)
		{
			beam->read(ini);
		}
	}

	if (beam != nullptr)
	{
		beam->validate();
	}
	return beam != nullptr;
}

void VisBeamArch::validate()
{
	if (tip_length < core_width)
	{
		tip_length = core_width;
	}

	if (type == 0)
	{
		if (tail_length < core_width)
		{
			tail_length = core_width;
		}
	}
	else if (type == 1)
	{
		if (tail_length < sec_core_width)
		{
			tail_length = sec_core_width;
		}
	}

	if (head_width < core_width)
	{
		head_width = core_width;
	}

	if (head_brightness < 0.01f)
	{
		head_brightness = 0.01f;
	}
	else if (head_brightness > 1.0f)
	{
		head_brightness = 1.0f;
	}

	if (trail_brightness < 0.01f)
	{
		trail_brightness = 0.01f;
	}
	else if (trail_brightness > 1.0f)
	{
		trail_brightness = 1.0f;
	}
}

VisBeamArch* VisBeamArch_Find(const CacheString& nickname)
{
	auto it = beams.find(nickname);
	return it != beams.end() ? &it->second : nullptr;
}
