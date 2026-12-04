#pragma once

#ifndef LANCER_SPACE_EFFECTTYPES_H
#define LANCER_SPACE_EFFECTTYPES_H

/*
 * space/EffectTypes.h
 *
 * The effect types: every effect archetype has one (its effect_type), and
 * every visual effect is listed and drawn by it (Effect::kind). The table of
 * the types has their defaults; the [EffectType] sections of the effects ini
 * files change them. The names are the ini file's.
 */

class INI_Reader;

enum EffectType
{
	EFT_NONE,
	EFT_EXPLOSION_SMALL,
	EFT_EXPLOSION_MEDIUM,
	EFT_EXPLOSION_LARGE,
	EFT_EXPLOSION_DEBRIS,
	EFT_EXPLOSION_SHIP,
	EFT_EXPLOSION_MISSILE,
	EFT_EXPLOSION_MINE,
	EFT_MUZZLE_FLASH,
	EFT_MUZZLE_LARGE_FLASH,
	EFT_MISSILE_DRIVE,
	EFT_WEAPON_PROJ,
	EFT_WEAPON_LARGE_PROJ,
	EFT_WEAPON_IMPACT,
	EFT_WEAPON_LARGE_IMPACT,
	EFT_WEAPON_COUNTER_MEASURE,
	EFT_WEAPON_MINE,
	EFT_DAMAGE_HULL,
	EFT_DAMAGE_LARGE_SHIELD,
	EFT_DAMAGE_SHIELD,
	EFT_DAMAGE_CRUISE,
	EFT_DAMAGE_SMOKE,
	EFT_DAMAGE_LARGE_SMOKE,
	EFT_DEBRIS_TRAIL,
	EFT_ENGINE_CONTRAIL,
	EFT_ENGINE_TRAIL,
	EFT_ENGINE_LARGE_TRAIL,
	EFT_ENGINE_FIRE,
	EFT_ENGINE_LARGE_FIRE,
	EFT_ENGINE_THRUSTER,
	EFT_EQUIP_CLOAK,
	EFT_EQUIP_LARGE_CLOAK,
	EFT_EQUIP_ATTACHED,
	EFT_EQUIP_ATTACHED_LARGE,
	EFT_EQUIP_ATTACHED_INSANELY_LARGE,
	EFT_MISC_DUST,
	EFT_MOTION_DUST,
	EFT_JUMP_EFFECTS,
	EFT_JUMP_GATE_EFFECTS,
	EFT_LANE_ACTIVE,
	EFT_LANE_TUBE,
	EFT_LANE_SHIP,
	EFT_LANE_SHIP_TRAVEL,
	EFT_CUSTOM_EFFECTS,
	EFT_CODE_PROJ_EFFECT,
	EFT_TRACTORBEAM,
	EFT_FLASHLIGHT,
	EFT_NUMTYPES					// also the type of an unknown name
};

// The level of detail classes of the effects (EffectTypeInfo::lod_type).
enum EffectLodType
{
	EFT_LOD_NONE,
	EFT_LOD_TRAIL,
	EFT_LOD_WEAPON,
	EFT_LOD_SMALL,
	EFT_LOD_MEDIUM,
	EFT_LOD_LARGE,
	EFT_LOD_SMALL_DISTANT,
	EFT_LOD_NUM_TYPES
};

// An effect type; the members are the [EffectType] keys.
struct EffectTypeInfo
{
	const char* nickname;
	float priority;
	float generic_priority;
	int lod_type;					// EffectLodType
	float radius;
	bool exist_offscreen;			// visibility = EXIST_OFFSCREEN
	bool update_offscreen;			// update = UPDATE_OFFSCREEN
	float run_time;
	float fps;
	float pbubble[2];
};

// The type of a nickname (EFT_NUMTYPES: unknown).
int EffectType_FromName(const char* name);

EffectTypeInfo* EffectType_GetInfo(int type);

// The type's effects are made: its priority reaches the detail setting
// (Effect_GetDetail).
bool EffectType_IsEnabled(int type);

// An [EffectType] section (false: no known nickname in it).
bool EffectType_Read(INI_Reader& ini);

#endif // LANCER_SPACE_EFFECTTYPES_H
