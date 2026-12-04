#include <DALib/DALib.h>

#include "Collision.h"
#include "Common.h"
#include "CommonInternal.h"
#include "EngineEquipConsts.h"
#include "ID_String.h"
#include "INI_Reader.h"
#include "PhySys.h"
#include "ShieldEquipConsts.h"
#include "ThrusterEquipConsts.h"
#include "TString.h"

/*
 * Constants.cpp
 *
 * constants.ini: ReadConstants reads its [Constants], [EngineEquipConsts],
 * [ShieldEquipConsts], [ThrusterEquipConsts], [PhySysConsts] and
 * [CommConsts] blocks into the tuning values and hands [CollisionConsts] to
 * Collision::Load. This file defines the values of [Constants] and
 * [CommConsts]; the others belong to their classes.
 */

// The sounds of the cargo jettison and of a gun that cannot fire, and the
// fuse a ship lights when it dies in a comm.
ID_String SND_CARGO_JETTISONED("cargo_jettison");
ID_String FIRE_FAILED_SOUND("fire_dry");
ID_String DEATH_COMM_FUSE("death_comm");

float COLLISION_DAMAGE_FACTOR = 0.25f;
float LOOT_OWNER_SAFE_TIME = 1.0f;
float LOOT_UNSEEN_LIFE_TIME = 60.0f;
float LOOT_UNSEEN_RADIUS = 2500.0f;
float JETTISONED_CARGO_VELOCITY = 10.0f;
float MUSIC_CROSS_FADE_DELAY = 30.0f;
float COMM_PLAYER_FAR_DIST = 2000.0f;
float COMM_PLAYER_FAR_DIST_ATTEN = -15.0f;
float CHATTER_MAX_DIST = 2000.0f;
float CHATTER_START_ATTEN = -5.0f;
float CHATTER_MAX_DIST_ATTEN = -20.0f;
int COMM_CONFLICT_PRIORITY_CUTOFF = -2;
float WALLA_MAX_DIST = 2500.0f;
float WALLA_MAX_DIST_ATTEN = -26.0f;
float WALLA_START_ATTEN = -8.0f;
int WALLA_PRIORITY_CUTOFF = -4;
float MUZZLE_CONE_ANGLE = 90.0f;
float FIRE_FAILED_DELAY = 1.0f;
float PLAYER_COLLISION_GROUP_HIT_PTS_SCALE = 1.0f;
float PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE = 1.0f;
int MAX_PLAYER_AMMO = 50;

namespace
{
	// TestValue and TestString of [Constants]: read, never used.
	float test_value = 3.1415f;
	TString<128> test_string("sample");

	// A value of a block: its name, its type and where it goes.
	enum class ConstantType
	{
		FLOAT,
		DOUBLE,
		INT,
		VECTOR,			// three numbers
		ID,				// an ID_String from a nickname
		TEXT,			// a TString<128>
	};

	struct Constant
	{
		const char* name;
		ConstantType type;
		void* value;
	};

	const Constant CONSTANTS[] =
	{
		{ "TestValue", ConstantType::FLOAT, &test_value },
		{ "TestString", ConstantType::TEXT, &test_string },
		{ "COLLISION_DAMAGE_FACTOR", ConstantType::FLOAT, &COLLISION_DAMAGE_FACTOR },
		{ "LOOT_OWNER_SAFE_TIME", ConstantType::FLOAT, &LOOT_OWNER_SAFE_TIME },
		{ "LOOT_UNSEEN_LIFE_TIME", ConstantType::FLOAT, &LOOT_UNSEEN_LIFE_TIME },
		{ "LOOT_UNSEEN_RADIUS", ConstantType::FLOAT, &LOOT_UNSEEN_RADIUS },
		{ "MUSIC_CROSS_FADE_DELAY", ConstantType::FLOAT, &MUSIC_CROSS_FADE_DELAY },
		{ "JETTISONED_CARGO_VELOCITY", ConstantType::FLOAT, &JETTISONED_CARGO_VELOCITY },
		{ "SND_CARGO_JETTISONED", ConstantType::ID, &SND_CARGO_JETTISONED },
		{ "MUZZLE_CONE_ANGLE", ConstantType::FLOAT, &MUZZLE_CONE_ANGLE },
		{ "FIRE_FAILED_SOUND", ConstantType::ID, &FIRE_FAILED_SOUND },
		{ "FIRE_FAILED_DELAY", ConstantType::FLOAT, &FIRE_FAILED_DELAY },
		{ "PLAYER_COLLISION_GROUP_HIT_PTS_SCALE", ConstantType::FLOAT, &PLAYER_COLLISION_GROUP_HIT_PTS_SCALE },
		{ "PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE", ConstantType::FLOAT, &PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE },
		{ "MAX_PLAYER_AMMO", ConstantType::INT, &MAX_PLAYER_AMMO },
	};

	const Constant ENGINE_EQUIP_CONSTS[] =
	{
		{ "CRUISING_SPEED", ConstantType::FLOAT, &EngineEquipConsts::CRUISING_SPEED },
		{ "CRUISE_ACCEL_TIME", ConstantType::FLOAT, &EngineEquipConsts::CRUISE_ACCEL_TIME },
		{ "CRUISE_DRAG", ConstantType::FLOAT, &EngineEquipConsts::CRUISE_DRAG },
		{ "CRUISE_DISRUPT_TIME", ConstantType::FLOAT, &EngineEquipConsts::CRUISE_DISRUPT_TIME },
		{ "MAX_DELTA_FX_THROTTLE", ConstantType::FLOAT, &EngineEquipConsts::MAX_DELTA_FX_THROTTLE },
		{ "MAX_ENGINE_FX_THROTTLE", ConstantType::FLOAT, &EngineEquipConsts::MAX_ENGINE_FX_THROTTLE },
		{ "THROTTLE_STEADY_TIME", ConstantType::FLOAT, &EngineEquipConsts::THROTTLE_STEADY_TIME },
		{ "THROTTLE_ATTEN_MOD_RANGE", ConstantType::FLOAT, &EngineEquipConsts::THROTTLE_ATTEN_MOD_RANGE },
		{ "DELTA_THROTTLE_ATTEN_MOD_CHANGING", ConstantType::FLOAT, &EngineEquipConsts::DELTA_THROTTLE_ATTEN_MOD_CHANGING },
		{ "DELTA_THROTTLE_ATTEN_MOD_STEADY", ConstantType::FLOAT, &EngineEquipConsts::DELTA_THROTTLE_ATTEN_MOD_STEADY },
		{ "CRUISE_STEADY_TIME", ConstantType::FLOAT, &EngineEquipConsts::CRUISE_STEADY_TIME },
		{ "DELTA_CRUISE_ATTEN_MOD_STEADY", ConstantType::FLOAT, &EngineEquipConsts::DELTA_CRUISE_ATTEN_MOD_STEADY },
		{ "CRUISE_ATTEN_MOD_RANGE", ConstantType::FLOAT, &EngineEquipConsts::CRUISE_ATTEN_MOD_RANGE },
	};

	const Constant SHIELD_EQUIP_CONSTS[] =
	{
		{ "HULL_DAMAGE_FACTOR", ConstantType::FLOAT, &ShieldEquipConsts::HULL_DAMAGE_FACTOR },
	};

	const Constant THRUSTER_EQUIP_CONSTS[] =
	{
		{ "INTERIOR_SOUND_NAME", ConstantType::ID, &ThrusterEquipConsts::INTERIOR_SOUND_NAME },
		{ "EXTERIOR_SOUND_NAME", ConstantType::ID, &ThrusterEquipConsts::EXTERIOR_SOUND_NAME },
		{ "MAX_VOLUME_FORCE", ConstantType::FLOAT, &ThrusterEquipConsts::MAX_VOLUME_FORCE },
		{ "MIN_VOLUME_FORCE", ConstantType::FLOAT, &ThrusterEquipConsts::MIN_VOLUME_FORCE },
		{ "INSIDE_CONE_ANGLE", ConstantType::FLOAT, &ThrusterEquipConsts::INSIDE_CONE_ANGLE },
		{ "OUTSIDE_CONE_ANGLE", ConstantType::FLOAT, &ThrusterEquipConsts::OUTSIDE_CONE_ANGLE },
		{ "OUTSIDE_CONE_ATTENUATION", ConstantType::FLOAT, &ThrusterEquipConsts::OUTSIDE_CONE_ATTENUATION },
	};

	const Constant PHYSYS_CONSTS[] =
	{
		{ "PHYSICAL_SIM_RATE", ConstantType::FLOAT, &PhySys::PHYSICAL_SIM_RATE },
		{ "MAX_SPAWNED_MINDIST_COUNT", ConstantType::INT, &PhySys::MAX_SPAWNED_MINDIST_COUNT },
		{ "ANOM_LIMITS_MAX_VELOCITY", ConstantType::FLOAT, &PhySys::ANOM_LIMITS_MAX_VELOCITY },
		{ "ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI", ConstantType::FLOAT, &PhySys::ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI },
		{ "MATERIAL_FRICTION", ConstantType::DOUBLE, &PhySys::MATERIAL_FRICTION },
		{ "MATERIAL_ELASTICITY", ConstantType::DOUBLE, &PhySys::MATERIAL_ELASTICITY },
		{ "MIN_TIME_BETWEEN_COLLISIONS", ConstantType::DOUBLE, &PhySys::MIN_TIME_BETWEEN_COLLISIONS },
		{ "RMGR_LOOK_AHEAD_TIME_WORLD", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_TIME_WORLD },
		{ "RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD },
		{ "RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD },
		{ "RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD },
		{ "RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD },
		{ "RMGR_LOOK_AHEAD_TIME_INTRA", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_TIME_INTRA },
		{ "RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA },
		{ "RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA },
		{ "RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA },
		{ "RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA", ConstantType::FLOAT, &PhySys::RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA },
		{ "DEFAULT_LINEAR_DAMPING", ConstantType::FLOAT, &PhySys::DEFAULT_LINEAR_DAMPING },
		{ "DEFAULT_ANGULAR_DAMPING", ConstantType::VECTOR, &PhySys::DEFAULT_ANGULAR_DAMPING },
		{ "GOLEM_CHILD_MASS", ConstantType::FLOAT, &PhySys::GOLEM_CHILD_MASS },
		{ "GOLEM_CHILD_LINEAR_DAMP", ConstantType::FLOAT, &PhySys::GOLEM_CHILD_LINEAR_DAMP },
		{ "GOLEM_CHILD_ANGULAR_DAMP", ConstantType::VECTOR, &PhySys::GOLEM_CHILD_ANGULAR_DAMP },
		{ "GOLEM_MAX_DELTA_POSITION", ConstantType::FLOAT, &PhySys::GOLEM_MAX_DELTA_POSITION },
		{ "GOLEM_DELTA_ORIENTATION", ConstantType::FLOAT, &PhySys::GOLEM_DELTA_ORIENTATION },
		{ "GOLEM_MAX_TRANSLATION_FORCE", ConstantType::VECTOR, &PhySys::GOLEM_MAX_TRANSLATION_FORCE },
		{ "GOLEM_MAX_TORQUE", ConstantType::FLOAT, &PhySys::GOLEM_MAX_TORQUE },
		{ "GOLEM_FORCE_FACTOR", ConstantType::FLOAT, &PhySys::GOLEM_FORCE_FACTOR },
		{ "GOLEM_DAMP_FACTOR", ConstantType::FLOAT, &PhySys::GOLEM_DAMP_FACTOR },
		{ "GOLEM_TORQUE_FACTOR", ConstantType::FLOAT, &PhySys::GOLEM_TORQUE_FACTOR },
		{ "GOLEM_ANGULAR_DAMP_FACTOR", ConstantType::FLOAT, &PhySys::GOLEM_ANGULAR_DAMP_FACTOR },
		{ "RC_MAX_DELTA_POSITION", ConstantType::FLOAT, &PhySys::RC_MAX_DELTA_POSITION },
		{ "RC_MAX_DELTA_ORIENTATION", ConstantType::FLOAT, &PhySys::RC_MAX_DELTA_ORIENTATION },
	};

	const Constant COMM_CONSTS[] =
	{
		{ "COMM_PLAYER_FAR_DIST", ConstantType::FLOAT, &COMM_PLAYER_FAR_DIST },
		{ "COMM_PLAYER_FAR_DIST_ATTEN", ConstantType::FLOAT, &COMM_PLAYER_FAR_DIST_ATTEN },
		{ "CHATTER_MAX_DIST", ConstantType::FLOAT, &CHATTER_MAX_DIST },
		{ "CHATTER_MAX_DIST_ATTEN", ConstantType::FLOAT, &CHATTER_MAX_DIST_ATTEN },
		{ "CHATTER_START_ATTEN", ConstantType::FLOAT, &CHATTER_START_ATTEN },
		{ "COMM_CONFLICT_PRIORITY_CUTOFF", ConstantType::INT, &COMM_CONFLICT_PRIORITY_CUTOFF },
		{ "WALLA_MAX_DIST", ConstantType::FLOAT, &WALLA_MAX_DIST },
		{ "WALLA_MAX_DIST_ATTEN", ConstantType::FLOAT, &WALLA_MAX_DIST_ATTEN },
		{ "WALLA_START_ATTEN", ConstantType::FLOAT, &WALLA_START_ATTEN },
		{ "WALLA_PRIORITY_CUTOFF", ConstantType::INT, &WALLA_PRIORITY_CUTOFF },
	};

	// The values of the block in 'table'; an unknown name is reported and
	// skipped.
	template <size_t N>
	void read_block(INI_Reader& ini, const Constant (&table)[N])
	{
		while (ini.read_value())
		{
			const Constant* constant = nullptr;
			for (const Constant& entry : table)
			{
				if (ini.is_value(entry.name))
				{
					constant = &entry;
					break;
				}
			}
			if (constant == nullptr)
			{
				COMMON_WARNING("Unknown Constant definition: %s", ini.get_line_ptr());
				continue;
			}

			switch (constant->type)
			{
			case ConstantType::FLOAT:
				*static_cast<float*>(constant->value) = static_cast<float>(ini.value_num(0));
				break;
			case ConstantType::DOUBLE:
				*static_cast<double*>(constant->value) = ini.value_num(0);
				break;
			case ConstantType::INT:
				*static_cast<int*>(constant->value) = LegacyFtol(ini.value_num(0));
				break;
			case ConstantType::VECTOR:
				{
					Vector* const vector = static_cast<Vector*>(constant->value);
					vector->x = static_cast<float>(ini.value_num(0));
					vector->y = static_cast<float>(ini.value_num(1));
					vector->z = static_cast<float>(ini.value_num(2));
				}
				break;
			case ConstantType::ID:
				*static_cast<ID_String*>(constant->value) = ini.get_value_ptr();
				break;
			case ConstantType::TEXT:
				*static_cast<TString<128>*>(constant->value) = ini.get_value_ptr();
				break;
			}
		}
	}
}

// False when the file cannot be opened; unknown blocks are skipped.
bool ReadConstants(const char* file_name)
{
	char path[MAX_PATH];
	GetFileSysPath(path, file_name, DALib::Data);

	INI_Reader ini;
	if (!ini.open(path, false))
	{
		return false;
	}

	while (ini.read_header())
	{
		if (ini.is_header("Constants"))
		{
			read_block(ini, CONSTANTS);
		}
		else if (ini.is_header("EngineEquipConsts"))
		{
			read_block(ini, ENGINE_EQUIP_CONSTS);
		}
		else if (ini.is_header("ShieldEquipConsts"))
		{
			read_block(ini, SHIELD_EQUIP_CONSTS);
		}
		else if (ini.is_header("ThrusterEquipConsts"))
		{
			read_block(ini, THRUSTER_EQUIP_CONSTS);
		}
		else if (ini.is_header("PhySysConsts"))
		{
			read_block(ini, PHYSYS_CONSTS);
		}
		else if (ini.is_header("CommConsts"))
		{
			read_block(ini, COMM_CONSTS);
		}
		else if (ini.is_header("CollisionConsts"))
		{
			Collision::Load(ini);
		}
	}
	return true;
}
