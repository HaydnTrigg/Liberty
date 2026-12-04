#include <map>

#include <Common/INI_Reader.h>
#include <Core/TempStr.h>
#include <DACOM/DACOM.h>

#include "cmn/EffectArch.h"
#include "cmn/SoundArch.h"
#include "cmn/VisEffectArch.h"
#include "space/EffectTypes.h"

/*
 * cmn/EffectArch.cpp
 *
 * The effect archetypes, kept by nickname id. main.cpp loads each file of
 * the effects list with EffectArch_Load.
 */

static std::map<unsigned int, EffectArch*> effects;

EffectArch::EffectArch() : effect_type(0), vis_effect(nullptr), vis_generic(nullptr), vis_beam(nullptr), snd_effect(nullptr)
{
	lgt_effect.range_scale = 1.0f;
	lgt_effect.time_scale = 1.0f;
	lgt_radius = 0.0f;
	flags = 0;
	refs = 0;
	lgt_color_value = 0xFFFFFFFF;
}

EffectArch::~EffectArch()
{
	const int count = refs;
	if (count > 0)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Destroying effect archetype (%s) with %d dangling references. See SSTEVENS",
			__FILE__, __LINE__, nickname.get_string(), count);
		for (int i = 0; i < count; i++)
		{
			Release();
		}
	}
}

bool EffectArch::read(INI_Reader& ini)
{
	if (ini.is_value("nickname"))
	{
		nickname = ID_String(ini.get_value_string());
	}
	else if (ini.is_value("effect_type"))
	{
		effect_type = EffectType_FromName(ini.get_value_string());
		if (effect_type == EFT_NUMTYPES)
		{
			ini.log_link("");
			GENERAL_ERROR("unknown effect type");
		}
		else
		{
			const EffectTypeInfo* info = EffectType_GetInfo(effect_type);
			if (info != nullptr)
			{
				looping = info->run_time < 0.0f;
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: EffectTypeInfo missing for EffectType (%d)", __FILE__, __LINE__, effect_type);
			}
		}
	}
	else if (ini.is_value("vis_effect"))
	{
		const CacheString name(ini.get_value_string());
		vis_effect = VisEffectArch_Find(name);
		if (vis_effect != nullptr)
		{
			vis_effect_name = vis_effect->nickname;
		}
		else
		{
			ini.log_link(TempStr("[Effect] %s couldn't find [VisEffect] %s.", nickname.get_string(), static_cast<const char*>(name)));
		}
	}
	else if (ini.is_value("vis_generic"))
	{
		const CacheString name(ini.get_value_string());
		vis_generic = VisEffectArch_Find(name);
		if (vis_generic == nullptr)
		{
			ini.log_link(TempStr("[Effect] %s couldn't find [VisEffect] %s.", nickname.get_string(), static_cast<const char*>(name)));
		}
	}
	else if (ini.is_value("vis_beam"))
	{
		const CacheString name(ini.get_value_string());
		vis_beam = VisBeamArch_Find(name);
		if (vis_beam == nullptr)
		{
			ini.log_link(TempStr("[Effect] %s couldn't find [VisBeam] %s.", nickname.get_string(), static_cast<const char*>(name)));
		}
	}
	else if (ini.is_value("snd_effect"))
	{
		const ID_String name(ini.get_value_string());
		snd_effect = SoundArch_Find(name);
		if (snd_effect == nullptr)
		{
			ini.log_link(TempStr("[Effect] %s couldn't find [Sound] %s.", nickname.get_string(), name.get_string()));
		}
	}
	else if (ini.is_value("lgt_effect"))
	{
		lgt_effect.name = ini.get_value_string();
	}
	else if (ini.is_value("lgt_range_scale"))
	{
		lgt_effect.range_scale = ini.get_value_float(0);
	}
	else if (ini.is_value("lgt_time_scale"))
	{
		lgt_effect.time_scale = ini.get_value_float(0);
	}
	else if (ini.is_value("lgt_radius"))
	{
		lgt_radius = ini.get_value_float(0);
	}
	else if (ini.is_value("lgt_color"))
	{
		lgt_color.r = static_cast<BYTE>(static_cast<int>(ini.get_value_float(0)));
		lgt_color.g = static_cast<BYTE>(static_cast<int>(ini.get_value_float(1)));
		lgt_color.b = static_cast<BYTE>(static_cast<int>(ini.get_value_float(2)));
	}
	else
	{
		return false;
	}
	return true;
}

void EffectArch::redefine(const EffectArch& other)
{
	if (other.vis_effect != vis_effect)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s: 'vis_effect' changed to %s", __FILE__, __LINE__, nickname.get_string(),
			other.vis_effect != nullptr ? static_cast<const char*>(other.vis_effect->alchemy) : "NULL");
		vis_effect = other.vis_effect;
		vis_effect_name = other.vis_effect_name;
	}

	if (other.snd_effect != snd_effect)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s: 'snd_effect' changed to %s", __FILE__, __LINE__, nickname.get_string(),
			other.snd_effect != nullptr ? other.snd_effect->get_file() : "NULL");
		snd_effect = other.snd_effect;
	}

	// As shipped: the light warnings print the old value where the others
	// print the nickname.
	if (!(other.lgt_effect.name == lgt_effect.name))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s: 'lgt_effect.name' changed to %s.", __FILE__, __LINE__,
			static_cast<const char*>(lgt_effect.name), static_cast<const char*>(other.lgt_effect.name));
		lgt_effect.name = other.lgt_effect.name;
	}
	if (other.lgt_effect.range_scale != lgt_effect.range_scale)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %.2f: 'lgt_effect.range_scale' changed to %.2f.", __FILE__, __LINE__,
			lgt_effect.range_scale, other.lgt_effect.range_scale);
		lgt_effect.range_scale = other.lgt_effect.range_scale;
	}
	if (other.lgt_effect.time_scale != lgt_effect.time_scale)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %.2f: 'lgt_effect.time_scale' changed to %.2f.", __FILE__, __LINE__,
			lgt_effect.time_scale, other.lgt_effect.time_scale);
		lgt_effect.time_scale = other.lgt_effect.time_scale;
	}
	if (other.lgt_color_value != lgt_color_value)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %x: 'lgt_color_value' changed to %x.", __FILE__, __LINE__,
			lgt_color_value, other.lgt_color_value);
		lgt_color_value = other.lgt_color_value;
	}
	if (other.lgt_radius != lgt_radius)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %2.f: 'lgt_radius' changed to %2.f.", __FILE__, __LINE__,
			lgt_radius, other.lgt_radius);
		lgt_radius = other.lgt_radius;
	}
	if (other.flags != flags)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %x: 'flags' changed to %x.", __FILE__, __LINE__, flags, other.flags);
		flags = other.flags;
	}
}

int EffectArch::AddRef(bool)
{
	if (vis_effect != nullptr)
	{
		vis_effect->AddRef();
	}
	if (snd_effect != nullptr)
	{
		snd_effect->AddRef();
	}
	return ++refs;
}

int EffectArch::Release()
{
	if (vis_effect != nullptr)
	{
		vis_effect->Release();
	}
	if (snd_effect != nullptr)
	{
		snd_effect->Release();
	}
	return --refs;
}

int EffectArch_Load(const char* file, bool redefine)
{
	VisEffectArch_Startup();

	const size_t count = effects.size();

	INI_Reader ini;
	if (ini.open(file, false))
	{
		while (ini.read_header())
		{
			if (ini.is_header("Effect"))
			{
				EffectArch* arch = new EffectArch;
				while (ini.read_value())
				{
					arch->read(ini);
				}

				auto [it, inserted] = effects.emplace(arch->nickname.id, arch);
				if (!inserted)
				{
					if (redefine)
					{
						it->second->redefine(*arch);
					}
					else
					{
						(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: [Effect] nickname = %s value is not unique. Aborted second version.",
							__FILE__, __LINE__, arch->nickname.get_string());
					}
					delete arch;
				}
			}
			else if (ini.is_header("EffectLOD"))
			{
				VisEffectArch_ReadLod(ini);
			}
			else if (ini.is_header("EffectType"))
			{
				EffectType_Read(ini);
			}
			else if (ini.is_header("VisEffect"))
			{
				VisEffectArch_Read(ini);
			}
			else if (ini.is_header("BeamSpear") || ini.is_header("BeamBolt"))
			{
				VisBeamArch_Read(ini);
			}
		}
	}

	return static_cast<int>(effects.size() - count);
}

void EffectArch_Shutdown()
{
	for (auto& [id, arch] : effects)
	{
		delete arch;
	}
	effects.clear();

	VisEffectArch_Shutdown();
}

EffectArch* EffectArch_Find(const unsigned int& id)
{
	auto it = effects.find(id);
	return it != effects.end() ? it->second : nullptr;
}
