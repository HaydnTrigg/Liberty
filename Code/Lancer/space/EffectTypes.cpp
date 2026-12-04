#include <string.h>

#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <DACOM/DACOM.h>

#include "cmn/EffectArch.h"
#include "space/Effect.h"
#include "space/EffectTypes.h"
#include "space/GameObject.h"

/*
 * space/EffectTypes.cpp
 *
 * The effect types with their defaults (the [EffectType] sections of the
 * effects ini files change them), and the lists of the effects an object
 * keeps (EffectList): an effect's three parts with a reference each; the
 * list stops them, lets the finished ones go each frame and hands those
 * attached to a part of the object to another object.
 */

// The types with their defaults: nickname, priority, generic_priority,
// lod_type, radius, visibility, update, run_time, fps, pbubble. The last
// entry is that of the unknown names.
static EffectTypeInfo effectTypes[EFT_NUMTYPES + 1] =
{
	{ "EFT_NONE", 0.0f, 0.0f, EFT_LOD_NONE, 10.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EXPLOSION_SMALL", 1.0f, 0.5f, EFT_LOD_SMALL, 10.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EXPLOSION_MEDIUM", 1.0f, 0.5f, EFT_LOD_MEDIUM, 50.0f, true, true, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EXPLOSION_LARGE", 1.0f, 0.5f, EFT_LOD_LARGE, 100.0f, true, true, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EXPLOSION_DEBRIS", 0.0f, 0.0f, EFT_LOD_SMALL, 10.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EXPLOSION_SHIP", 1.0f, 0.5f, EFT_LOD_MEDIUM, 50.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EXPLOSION_MISSILE", 0.0f, 0.0f, EFT_LOD_SMALL_DISTANT, 7.5f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EXPLOSION_MINE", 0.0f, 0.0f, EFT_LOD_SMALL_DISTANT, 7.5f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_MUZZLE_FLASH", 0.0f, 0.0f, EFT_LOD_SMALL_DISTANT, 5.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_MUZZLE_LARGE_FLASH", 1.0f, 0.5f, EFT_LOD_SMALL_DISTANT, 7.5f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_MISSILE_DRIVE", 0.5f, 0.5f, EFT_LOD_WEAPON, 100.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_WEAPON_PROJ", 1.0f, 0.5f, EFT_LOD_WEAPON, 15.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_WEAPON_LARGE_PROJ", 1.0f, 0.5f, EFT_LOD_LARGE, 50.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_WEAPON_IMPACT", 0.5f, 0.5f, EFT_LOD_SMALL_DISTANT, 7.5f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_WEAPON_LARGE_IMPACT", 1.0f, 0.5f, EFT_LOD_MEDIUM, 20.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_WEAPON_COUNTER_MEASURE", 1.0f, 0.5f, EFT_LOD_SMALL_DISTANT, 7.5f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_WEAPON_MINE", 1.0f, 0.5f, EFT_LOD_MEDIUM, 20.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_DAMAGE_HULL", 0.5f, 0.5f, EFT_LOD_SMALL_DISTANT, 7.5f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_DAMAGE_LARGE_SHIELD", 1.0f, 0.5f, EFT_LOD_LARGE, 100.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_DAMAGE_SHIELD", 0.5f, 0.5f, EFT_LOD_SMALL, 5.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_DAMAGE_CRUISE", 0.5f, 0.5f, EFT_LOD_SMALL_DISTANT, 7.5f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_DAMAGE_SMOKE", 0.5f, 0.5f, EFT_LOD_MEDIUM, 20.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_DAMAGE_LARGE_SMOKE", 0.5f, 0.5f, EFT_LOD_LARGE, 20.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_DEBRIS_TRAIL", 0.5f, 0.5f, EFT_LOD_SMALL, 5.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_ENGINE_CONTRAIL", 0.0f, 0.0f, EFT_LOD_SMALL, 5.0f, true, true, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_ENGINE_TRAIL", 1.0f, 0.5f, EFT_LOD_TRAIL, 100.0f, true, true, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_ENGINE_LARGE_TRAIL", 1.0f, 0.5f, EFT_LOD_TRAIL, 100.0f, true, true, -1.0f, 5.0f, { 500.0f, 2000.0f } },
	{ "EFT_ENGINE_FIRE", 0.5f, 0.5f, EFT_LOD_SMALL_DISTANT, 7.5f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_ENGINE_LARGE_FIRE", 0.5f, 0.5f, EFT_LOD_SMALL_DISTANT, 25.0f, true, false, -1.0f, 5.0f, { 250.0f, 1000.0f } },
	{ "EFT_ENGINE_THRUSTER", 0.0f, 0.0f, EFT_LOD_SMALL_DISTANT, 7.5f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EQUIP_CLOAK", 1.0f, 0.5f, EFT_LOD_SMALL, 5.0f, false, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EQUIP_LARGE_CLOAK", 1.0f, 0.5f, EFT_LOD_MEDIUM, 100.0f, false, false, -1.0f, 5.0f, { 500.0f, 1500.0f } },
	{ "EFT_EQUIP_ATTACHED", 1.0f, 0.5f, EFT_LOD_LARGE, 100.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_EQUIP_ATTACHED_LARGE", 1.0f, 0.5f, EFT_LOD_LARGE, 500.0f, true, false, -1.0f, 5.0f, { 1000.0f, 5000.0f } },
	{ "EFT_EQUIP_ATTACHED_INSANELY_LARGE", 1.0f, 0.5f, EFT_LOD_LARGE, 500.0f, true, false, -1.0f, 5.0f, { 1000.0f, 5000.0f } },
	{ "EFT_MISC_DUST", 0.5f, 0.5f, EFT_LOD_NONE, 500.0f, true, true, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_MOTION_DUST", 1.0f, 1.0f, EFT_LOD_NONE, 500.0f, true, true, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_JUMP_EFFECTS", 1.0f, 0.5f, EFT_LOD_NONE, 0.0f, true, true, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_JUMP_GATE_EFFECTS", 1.0f, 0.5f, EFT_LOD_NONE, 0.0f, true, true, -1.0f, 5.0f, { 1000.0f, 2500.0f } },
	{ "EFT_LANE_ACTIVE", 0.5f, 0.5f, EFT_LOD_NONE, 50.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_LANE_TUBE", 1.0f, 0.5f, EFT_LOD_NONE, 50.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_LANE_SHIP", 0.5f, 0.5f, EFT_LOD_MEDIUM, 50.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_LANE_SHIP_TRAVEL", 0.5f, 0.5f, EFT_LOD_MEDIUM, 50.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_CUSTOM_EFFECTS", 0.0f, 0.0f, EFT_LOD_LARGE, -1.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_CODE_PROJ_EFFECT", 1.0f, 0.5f, EFT_LOD_WEAPON, 15.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_TRACTORBEAM", 1.0f, 1.0f, EFT_LOD_NONE, -1.0f, true, true, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_FLASHLIGHT", 1.0f, 1.0f, EFT_LOD_NONE, -1.0f, true, false, -1.0f, 5.0f, { 100.0f, 500.0f } },
	{ "EFT_NUMTYPES", 0.0f, 0.0f, EFT_LOD_NONE, 10.0f, false, false, 15.0f, 5.0f, { 100.0f, 500.0f } }
};

// The names of the level of detail classes (lod_type).
static const char* const lodTypeNames[EFT_LOD_NUM_TYPES + 1] =
{
	"EFT_LOD_NONE",
	"EFT_LOD_TRAIL",
	"EFT_LOD_WEAPON",
	"EFT_LOD_SMALL",
	"EFT_LOD_MEDIUM",
	"EFT_LOD_LARGE",
	"EFT_LOD_SMALL_DISTANT",
	"EFT_LOD_NUM_TYPES"
};

// ---- EffectList ---------------------------------------------------------------

void EffectList::add(const EffectInstance& instance)
{
	list.push_back(instance);
}

// The list's copy let go, the caller's stopped and let go. (The list's
// element stays, empty: purge lets it go.)
bool EffectList::remove(EffectInstance& instance)
{
	for (EffectInstance& item : list)
	{
		if (item.effect == instance.effect && item.sound == instance.sound && item.light == instance.light)
		{
			item.release();
			instance.stop();
			return true;
		}
	}
	return false;
}

// The finished instances let go; the effects of the others shown this frame.
void EffectList::purge()
{
	auto it = list.begin();
	while (it != list.end())
	{
		if (!it->alive())
		{
			it = list.erase(it);
		}
		else
		{
			if (it->effect)
			{
				it->effect->show();
			}
			++it;
		}
	}
}

void EffectList::clear(unsigned int type)
{
	for (EffectInstance& item : list)
	{
		if (type == 0 || (item.arch && static_cast<unsigned int>(item.arch->effect_type) == type))
		{
			item.stop();
		}
	}
	list.clear();
}

// The effects attached to the root's part or below it: those still playing
// handed to the target's list (and to the target), the others stopped and
// let go (all of them without a target).
void EffectList::transfer(INSTANCE_INDEX root, GameObject* target)
{
	auto it = list.begin();
	while (it != list.end())
	{
		auto current = it++;
		EffectInstance& instance = *current;

		INSTANCE_INDEX index = -1;
		if (instance.effect)
		{
			index = instance.effect->instance;
		}
		else if (instance.sound)
		{
			index = instance.sound->get_instance();
		}
		else if (instance.light)
		{
			index = instance.light->instance;
		}

		if (index != -1 && IsDescendant(root, index))
		{
			if (!target)
			{
				instance.stop();
			}
			else if (instance.alive())
			{
				target->effects.add(instance);
				if (instance.effect)
				{
					instance.effect->set_owner(target);
				}
			}
			else
			{
				instance.stop();
			}
			list.erase(current);
		}
	}
}

// ---- The effect types ---------------------------------------------------------

int EffectType_FromName(const char* name)
{
	int type;
	for (type = 0; type < EFT_NUMTYPES; type++)
	{
		if (strcmp(effectTypes[type].nickname, name) == 0)
		{
			break;
		}
	}
	return type;
}

EffectTypeInfo* EffectType_GetInfo(int type)
{
	return &effectTypes[type];
}

bool EffectType_IsEnabled(int type)
{
	return EffectType_GetInfo(type)->priority >= Effect_GetDetail();
}

bool EffectType_Read(INI_Reader& ini)
{
	EffectTypeInfo* info = nullptr;
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			const int type = EffectType_FromName(ini.get_value_string());
			if (type >= EFT_NUMTYPES)
			{
				GENERAL_WARNING("EffectTypes: unknown type");
				ini.log_link("EffectTypes");
			}
			else
			{
				info = EffectType_GetInfo(type);
			}
		}
		else if (info)
		{
			if (ini.is_value("priority"))
			{
				info->priority = ini.get_value_float(0);
			}
			else if (ini.is_value("generic_priority"))
			{
				info->generic_priority = ini.get_value_float(0);
			}
			else if (ini.is_value("lod_type"))
			{
				for (int lod = EFT_LOD_TRAIL; lod < EFT_LOD_NUM_TYPES; lod++)
				{
					if (_stricmp(ini.get_value_string(), lodTypeNames[lod]) == 0)
					{
						info->lod_type = lod;
						break;
					}
				}
			}
			else if (ini.is_value("radius"))
			{
				float radius = ini.get_value_float(0);
				if (radius < 0.0f)
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: effect type (%s) has negative radius", __FILE__, __LINE__,
						info->nickname);
					radius = 1.0f;
				}
				info->radius = radius;
			}
			else if (ini.is_value("visibility"))
			{
				info->exist_offscreen = _stricmp(ini.get_value_string(), "EXIST_OFFSCREEN") == 0;
			}
			else if (ini.is_value("update"))
			{
				info->update_offscreen = _stricmp(ini.get_value_string(), "UPDATE_OFFSCREEN") == 0;
			}
			else if (ini.is_value("run_time"))
			{
				info->run_time = ini.get_value_float(0);
			}
			else if (ini.is_value("fps"))
			{
				info->fps = ini.get_value_float(0);
			}
			else if (ini.is_value("pbubble"))
			{
				info->pbubble[0] = ini.get_value_float(0);
				info->pbubble[1] = ini.get_value_float(1);
				if (info->pbubble[1] < info->pbubble[0])
				{
					GENERAL_WARNING("pbubble ranges backwards");
					ini.log_link("EffectTypes");
				}
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: EffectType (%s) has unknown parameter (%s)", __FILE__, __LINE__,
					info->nickname, ini.get_name());
			}
		}
	}
	return info != nullptr;
}
