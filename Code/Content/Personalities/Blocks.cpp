#include <string.h>

#include <x86math/Transform.h>

#include "ContentBase.h"
#include "Personalities/Personalities.h"

/*
 * Blocks.cpp
 *
 * The readers of the [<Block>] sections of the pilot files
 * (missions\pilots_population.ini, missions\pilots_story.ini): one per block
 * of pub::AI::Personality. Every key sets the member of its name; angles are
 * given in degrees, booleans as TRUE / FALSE, the weights of the styles and
 * directions as "<NAME>, weight", the toughness and the other choices by
 * name.
 */

namespace
{
	typedef pub::AI::Personality Personality;

	// The directions of the dodge and break weights.
	const NamedValue DIRECTIONS[] =
	{
		{ "LEFT", 0 },
		{ "RIGHT", 1 },
		{ "UP", 2 },
		{ "DOWN", 3 },
	};

	const NamedValue EVADE_DODGE_STYLES[] =
	{
		{ "WAGGLE", 0 },
		{ "WAGGLE_RANDOM", 1 },
		{ "SLIDE", 2 },
		{ "CORKSCREW", 3 },
	};

	const NamedValue EVADE_BREAK_STYLES[] =
	{
		{ "SIDEWAYS", 0 },
		{ "OUTRUN", 1 },
		{ "REVERSE", 2 },
	};

	const NamedValue BUZZ_HEAD_TOWARD_STYLES[] =
	{
		{ "STRAIGHT_TO", 0 },
		{ "SLIDE", 1 },
		{ "WAGGLE", 2 },
	};

	const NamedValue BUZZ_PASS_BY_STYLES[] =
	{
		{ "STRAIGHT_BY", 0 },
		{ "BREAK_AWAY", 1 },
		{ "ENGINE_KILL", 2 },
	};

	const NamedValue FORMATION_EXIT_MODES[] =
	{
		{ "BREAK_AWAY_FROM_CENTER", 0 },
		{ "BREAK_AWAY_FROM_CENTER_AFTERBURNER", 1 },
		{ "BRAKE_REVERSE", 2 },
		{ "OUTRUN", 3 },
		{ "NOTHING", 5 },
	};

	const NamedValue FIRE_STYLES[] =
	{
		{ "MULTIPLE", 0 },
		{ "SINGLE", 1 },
	};

	const NamedValue TOUGHNESSES[] =
	{
		{ "EASIEST", Personality::EASIEST },
		{ "EASY", Personality::EASY },
		{ "EQUAL", Personality::EQUAL },
		{ "HARD", Personality::HARD },
		{ "HARDEST", Personality::HARDEST },
	};

	const NamedValue FIELD_TARGETINGS[] =
	{
		{ "NEVER", 0 },
		{ "LOW_DENSITY", 1 },
		{ "HIGH_DENSITY", 2 },
		{ "ALWAYS", 3 },
	};

	// The target classes of attack_order / attack_preference (JobStruct's
	// AttackOrder::type; 12 ends the list).
	const NamedValue ATTACK_TARGETS[] =
	{
		{ "FIGHTER", 0 },
		{ "FREIGHTER", 1 },
		{ "TRANSPORT", 2 },
		{ "GUNBOAT", 3 },
		{ "CRUISER", 4 },
		{ "CAPITAL", 5 },
		{ "TRADELANE", 6 },
		{ "JUMPGATE", 7 },
		{ "WEAPONS_PLATFORM", 8 },
		{ "DESTROYABLE_DEPOT", 9 },
		{ "SOLAR", 10 },
		{ "ANYTHING", 11 },
	};

	const int ATTACK_TARGET_END = 12;

	// The parts of attack_subtarget_order (7 ends the list).
	const NamedValue SUBTARGETS[] =
	{
		{ "ANYTHING", 6 },
		{ "GUNS", 0 },
		{ "TURRETS", 1 },
		{ "LAUNCHERS", 2 },
		{ "TOWERS", 3 },
		{ "ENGINES", 4 },
		{ "HULL", 5 },
	};

	const int SUBTARGET_END = 7;

	template <unsigned int N>
	bool FindName(const NamedValue (&table)[N], const char* name, int& value)
	{
		return FindNamedValue(table, N, name, value);
	}

	// "TRUE" is true, "FALSE" false, anything else true.
	bool StringToBool(const char* value)
	{
		return _stricmp(value, "FALSE") != 0;
	}

	bool ReadBool(INI_Reader& ini)
	{
		return StringToBool(ini.get_value_string());
	}

	// An angle in degrees, in radians.
	float ReadAngle(INI_Reader& ini)
	{
		return ini.get_value_float(0) * MUL_DEG_TO_RAD;
	}

	// "<NAME>, weight": the weight of the named entry of 'weights' (an
	// unknown name is ignored).
	template <unsigned int N>
	void ReadWeight(INI_Reader& ini, const NamedValue (&names)[N], float* weights)
	{
		const char* name = ini.get_value_string(0);
		const float weight = ini.get_value_float(1);
		int index;
		if (FindName(names, name, index))
		{
			weights[index] = weight;
		}
	}

	// A toughness by name (anything else EQUAL).
	Personality::TOUGHNESS_TYPE ReadToughness(INI_Reader& ini)
	{
		int toughness = Personality::EQUAL;
		FindName(TOUGHNESSES, ini.get_value_string(), toughness);
		return static_cast<Personality::TOUGHNESS_TYPE>(toughness);
	}

	// attack_order = <class>, <class> ...: each class an entry at 5000 with
	// every weapon; classes past the 12th are ignored (room for the end).
	// (As shipped: ANYTHING also added a bare entry first, and the number of
	// classes was not checked.)
	void ReadAttackOrder(Personality::JobStruct& block, char* value)
	{
		const char delimiters[] = " ,\t\n";
		const unsigned int last = _countof(block.attack_order) - 1;
		unsigned int count = 0;
		for (char* token = strtok(value, delimiters); token != nullptr && count < last; token = strtok(nullptr, delimiters))
		{
			int type;
			if (FindName(ATTACK_TARGETS, token, type))
			{
				block.attack_order[count].type = type;
				block.attack_order[count].distance = 5000.0f;
				block.attack_order[count].weapons = 15;
				count++;
			}
		}
		block.attack_order[count].type = ATTACK_TARGET_END;
	}

	// attack_preference = <class>, <distance>, <weapons>: entry 'index' of the
	// attack list (the lines are counted; the 13th and later are ignored); the
	// weapons are GUNS 1, GUIDED 2, UNGUIDED 4, TORPEDO 8 (substrings: UNGUIDED
	// sets GUIDED too). (As shipped: only the 13th line was ignored; later ones
	// were written past the list.)
	void ReadAttackPreference(Personality::JobStruct& block, INI_Reader& ini, int index)
	{
		if (index >= static_cast<int>(_countof(block.attack_order)) - 1)
		{
			return;
		}

		int type;
		if (FindName(ATTACK_TARGETS, ini.get_value_string(0), type))
		{
			Personality::JobStruct::AttackOrder& order = block.attack_order[index];
			order.type = type;
			order.distance = ini.get_value_float(1);
			order.weapons = 0;

			char weapons[260] = {};
			strncpy(weapons, ini.get_value_string(2), sizeof(weapons) - 1);
			_strupr(weapons);
			if (strstr(weapons, "GUNS") != nullptr)
			{
				order.weapons |= 1;
			}
			if (strstr(weapons, "GUIDED") != nullptr)
			{
				order.weapons |= 2;
			}
			if (strstr(weapons, "UNGUIDED") != nullptr)
			{
				order.weapons |= 4;
			}
			if (strstr(weapons, "TORPEDO") != nullptr)
			{
				order.weapons |= 8;
			}
		}
		block.attack_order[index + 1].type = ATTACK_TARGET_END;
	}

	// attack_subtarget_order = <part>, <part> ...: parts past the 7th are
	// ignored (room for the end). (As shipped: the number of parts was not
	// checked.)
	void ReadAttackSubtargetOrder(Personality::JobStruct& block, char* value)
	{
		const char delimiters[] = " ,\t\n";
		const unsigned int last = _countof(block.attack_subtarget_order) - 1;
		unsigned int count = 0;
		for (char* token = strtok(value, delimiters); token != nullptr && count < last; token = strtok(nullptr, delimiters))
		{
			int part;
			if (FindName(SUBTARGETS, token, part))
			{
				block.attack_subtarget_order[count++] = part;
			}
		}
		block.attack_subtarget_order[count] = SUBTARGET_END;
	}

	// loot_preference: LT_ALL, LT_NONE or any of LT_COMMODITIES 1,
	// LT_EQUIPMENT 2, LT_POTIONS 4 (substrings).
	int ReadLootPreference(const char* value)
	{
		if (strstr(value, "LT_ALL") != nullptr)
		{
			return 7;
		}
		if (strstr(value, "LT_NONE") != nullptr)
		{
			return 0;
		}

		int loot = 0;
		if (strstr(value, "LT_COMMODITIES") != nullptr)
		{
			loot = 1;
		}
		if (strstr(value, "LT_EQUIPMENT") != nullptr)
		{
			loot |= 2;
		}
		if (strstr(value, "LT_POTIONS") != nullptr)
		{
			loot |= 4;
		}
		return loot;
	}
}

void ReadEvadeDodgeBlock(INI_Reader& ini, Personality::EvadeDodgeUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("evade_activate_range"))
		{
			block.evade_activate_range = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_cone_angle"))
		{
			block.evade_dodge_cone_angle = ReadAngle(ini);
		}
		else if (ini.is_value("evade_dodge_cone_angle_variance_percent"))
		{
			block.evade_dodge_cone_angle_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_waggle_axis_cone_angle"))
		{
			block.evade_dodge_waggle_axis_cone_angle = ReadAngle(ini);
		}
		else if (ini.is_value("evade_dodge_roll_angle"))
		{
			block.evade_dodge_roll_angle = ReadAngle(ini);
		}
		else if (ini.is_value("evade_dodge_interval_time"))
		{
			block.evade_dodge_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_interval_time_variance_percent"))
		{
			block.evade_dodge_interval_time_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_distance"))
		{
			block.evade_dodge_distance = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_time"))
		{
			block.evade_dodge_time = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_slide_throttle"))
		{
			block.evade_dodge_slide_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_turn_throttle"))
		{
			block.evade_dodge_turn_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_corkscrew_roll_throttle"))
		{
			block.evade_dodge_corkscrew_roll_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_corkscrew_roll_flip_direction"))
		{
			block.evade_dodge_corkscrew_roll_flip_direction = ReadBool(ini);
		}
		else if (ini.is_value("evade_dodge_corkscrew_turn_throttle"))
		{
			block.evade_dodge_corkscrew_turn_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_direction_weight"))
		{
			ReadWeight(ini, DIRECTIONS, block.evade_dodge_direction_weight);
		}
		else if (ini.is_value("evade_dodge_style_weight"))
		{
			ReadWeight(ini, EVADE_DODGE_STYLES, block.evade_dodge_style_weight);
		}
	}
}

void ReadEvadeBreakBlock(INI_Reader& ini, Personality::EvadeBreakUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("evade_break_time"))
		{
			block.evade_break_time = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_break_interval_time"))
		{
			block.evade_break_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_break_afterburner_delay"))
		{
			block.evade_break_afterburner_delay = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_break_afterburner_delay_variance_percent"))
		{
			block.evade_break_afterburner_delay_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_break_direction_weight"))
		{
			ReadWeight(ini, DIRECTIONS, block.evade_break_direction_weight);
		}
		else if (ini.is_value("evade_break_roll_throttle"))
		{
			block.evade_break_roll_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_break_turn_throttle"))
		{
			block.evade_break_turn_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_break_style_weight"))
		{
			ReadWeight(ini, EVADE_BREAK_STYLES, block.evade_break_style_weight);
		}
		else if (ini.is_value("evade_break_attempt_reverse_time"))
		{
			block.evade_break_attempt_reverse_time = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_break_reverse_distance"))
		{
			block.evade_break_reverse_distance = ini.get_value_float(0);
		}
	}
}

void ReadBuzzHeadTowardBlock(INI_Reader& ini, Personality::BuzzHeadTowardUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("buzz_head_toward_style_weight"))
		{
			ReadWeight(ini, BUZZ_HEAD_TOWARD_STYLES, block.buzz_head_toward_style_weight);
		}
		else if (ini.is_value("buzz_min_distance_to_head_toward"))
		{
			block.buzz_min_distance_to_head_toward = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_min_distance_to_head_toward_variance_percent"))
		{
			block.buzz_min_distance_to_head_toward_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_max_time_to_head_away"))
		{
			block.buzz_max_time_to_head_away = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_head_toward_engine_throttle"))
		{
			block.buzz_head_toward_engine_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_head_toward_turn_throttle"))
		{
			block.buzz_head_toward_turn_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_head_toward_roll_throttle"))
		{
			block.buzz_head_toward_roll_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_head_toward_roll_flip_direction"))
		{
			block.buzz_head_toward_roll_flip_direction = ReadBool(ini);
		}
		else if (ini.is_value("buzz_slide_throttle"))
		{
			block.buzz_slide_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_slide_interval_time"))
		{
			block.buzz_slide_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_slide_interval_time_variance_percent"))
		{
			block.buzz_slide_interval_time_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_dodge_direction_weight"))
		{
			ReadWeight(ini, DIRECTIONS, block.buzz_dodge_direction_weight);
		}
		else if (ini.is_value("buzz_dodge_turn_throttle"))
		{
			block.buzz_dodge_turn_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_dodge_cone_angle"))
		{
			block.buzz_dodge_cone_angle = ReadAngle(ini);
		}
		else if (ini.is_value("buzz_dodge_cone_angle_variance_percent"))
		{
			block.buzz_dodge_cone_angle_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_dodge_waggle_axis_cone_angle"))
		{
			block.buzz_dodge_waggle_axis_cone_angle = ReadAngle(ini);
		}
		else if (ini.is_value("buzz_dodge_roll_angle"))
		{
			block.buzz_dodge_roll_angle = ReadAngle(ini);
		}
		else if (ini.is_value("buzz_dodge_interval_time"))
		{
			block.buzz_dodge_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_dodge_interval_time_variance_percent"))
		{
			block.buzz_dodge_interval_time_variance_percent = ini.get_value_float(0);
		}
	}
}

// (As shipped: buzz_break_direction_cone_angle is not converted from degrees,
// unlike the other angles.)
void ReadBuzzPassByBlock(INI_Reader& ini, Personality::BuzzPassByUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("buzz_pass_by_style_weight"))
		{
			ReadWeight(ini, BUZZ_PASS_BY_STYLES, block.buzz_pass_by_style_weight);
		}
		else if (ini.is_value("buzz_distance_to_pass_by"))
		{
			block.buzz_distance_to_pass_by = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_pass_by_time"))
		{
			block.buzz_pass_by_time = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_break_direction_weight"))
		{
			ReadWeight(ini, DIRECTIONS, block.buzz_break_direction_weight);
		}
		else if (ini.is_value("buzz_break_direction_cone_angle"))
		{
			block.buzz_break_direction_cone_angle = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_break_turn_throttle"))
		{
			block.buzz_break_turn_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_pass_by_roll_throttle"))
		{
			block.buzz_pass_by_roll_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("buzz_drop_bomb_on_pass_by"))
		{
			block.buzz_drop_bomb_on_pass_by = ReadBool(ini);
		}
	}
}

void ReadTrailBlock(INI_Reader& ini, Personality::TrailUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("trail_lock_cone_angle"))
		{
			block.trail_lock_cone_angle = ReadAngle(ini);
		}
		else if (ini.is_value("trail_break_time"))
		{
			block.trail_break_time = ini.get_value_float(0);
		}
		else if (ini.is_value("trail_min_no_lock_time"))
		{
			block.trail_min_no_lock_time = ini.get_value_float(0);
		}
		else if (ini.is_value("trail_break_roll_throttle"))
		{
			block.trail_break_roll_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("trail_break_afterburner"))
		{
			block.trail_break_afterburner = ReadBool(ini);
		}
		else if (ini.is_value("trail_max_turn_throttle"))
		{
			block.trail_max_turn_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("trail_distance"))
		{
			block.trail_distance = ini.get_value_float(0);
		}
	}
}

void ReadStrafeBlock(INI_Reader& ini, Personality::StrafeUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("strafe_run_away_distance"))
		{
			block.strafe_run_away_distance = ini.get_value_float(0);
		}
		else if (ini.is_value("strafe_attack_throttle"))
		{
			block.strafe_attack_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("strafe_turn_throttle"))
		{
			block.strafe_turn_throttle = ini.get_value_float(0);
		}
	}
}

void ReadEngineKillBlock(INI_Reader& ini, Personality::EngineKillUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("engine_kill_search_time"))
		{
			block.engine_kill_search_time = ini.get_value_float(0);
		}
		else if (ini.is_value("engine_kill_face_time"))
		{
			block.engine_kill_face_time = ini.get_value_float(0);
		}
		else if (ini.is_value("engine_kill_use_afterburner"))
		{
			block.engine_kill_use_afterburner = ReadBool(ini) ? 1.0f : 0.0f;
		}
		else if (ini.is_value("engine_kill_afterburner_time"))
		{
			block.engine_kill_afterburner_time = ini.get_value_float(0);
		}
		else if (ini.is_value("engine_kill_max_target_distance"))
		{
			block.engine_kill_max_target_distance = ini.get_value_float(0);
		}
	}
}

void ReadRepairBlock(INI_Reader& ini, Personality::RepairUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("use_shield_repair_pre_delay"))
		{
			block.use_shield_repair_pre_delay = ini.get_value_float(0);
		}
		else if (ini.is_value("use_shield_repair_post_delay"))
		{
			block.use_shield_repair_post_delay = ini.get_value_float(0);
		}
		else if (ini.is_value("use_shield_repair_at_damage_percent"))
		{
			block.use_shield_repair_at_damage_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("use_hull_repair_pre_delay"))
		{
			block.use_hull_repair_pre_delay = ini.get_value_float(0);
		}
		else if (ini.is_value("use_hull_repair_post_delay"))
		{
			block.use_hull_repair_post_delay = ini.get_value_float(0);
		}
		else if (ini.is_value("use_hull_repair_at_damage_percent"))
		{
			block.use_hull_repair_at_damage_percent = ini.get_value_float(0);
		}
	}
}

void ReadGunBlock(INI_Reader& ini, Personality::GunUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("gun_fire_interval_time"))
		{
			block.gun_fire_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("gun_fire_interval_variance_percent"))
		{
			block.gun_fire_interval_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("gun_fire_burst_interval_time"))
		{
			block.gun_fire_burst_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("gun_fire_burst_interval_variance_percent"))
		{
			block.gun_fire_burst_interval_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("auto_turret_burst_interval_variance_percent"))
		{
			block.auto_turret_burst_interval_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("gun_fire_no_burst_interval_time"))
		{
			block.gun_fire_no_burst_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("gun_fire_accuracy_cone_angle"))
		{
			block.gun_fire_accuracy_cone_angle = ReadAngle(ini);
		}
		else if (ini.is_value("gun_fire_accuracy_power"))
		{
			block.gun_fire_accuracy_power = ini.get_value_float(0);
		}
		else if (ini.is_value("gun_fire_accuracy_power_npc"))
		{
			block.gun_fire_accuracy_power_npc = ini.get_value_float(0);
		}
		else if (ini.is_value("gun_target_point_switch_time"))
		{
			block.gun_target_point_switch_time = ini.get_value_float(0);
		}
		else if (ini.is_value("gun_range_threshold"))
		{
			block.gun_range_threshold = ini.get_value_float(0);
		}
		else if (ini.is_value("gun_range_threshold_variance_percent"))
		{
			block.gun_range_threshold_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("auto_turret_interval_time"))
		{
			block.auto_turret_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("auto_turret_burst_interval_time"))
		{
			block.auto_turret_burst_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("auto_turret_no_burst_interval_time"))
		{
			block.auto_turret_no_burst_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("fire_style"))
		{
			// Anything but MULTIPLE is SINGLE.
			int style = 1;
			FindName(FIRE_STYLES, ini.get_value_string(), style);
			block.fire_style = style;
		}
	}
}

void ReadMineBlock(INI_Reader& ini, Personality::MineUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("mine_launch_interval"))
		{
			block.mine_launch_interval = ini.get_value_float(0);
		}
		else if (ini.is_value("mine_launch_cone_angle"))
		{
			block.mine_launch_cone_angle = ReadAngle(ini);
		}
		else if (ini.is_value("mine_launch_range"))
		{
			block.mine_launch_range = ini.get_value_float(0);
		}
	}
}

void ReadMissileBlock(INI_Reader& ini, Personality::MissileUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("missile_launch_range"))
		{
			block.missile_launch_range = ini.get_value_float(0);
		}
		else if (ini.is_value("missile_launch_allow_out_of_range"))
		{
			block.missile_launch_allow_out_of_range = ReadBool(ini);
		}
		else if (ini.is_value("missile_launch_interval_time"))
		{
			block.missile_launch_interval_time = ini.get_value_float(0);
		}
		else if (ini.is_value("missile_launch_interval_variance_percent"))
		{
			block.missile_launch_interval_variance_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("missile_launch_cone_angle"))
		{
			block.missile_launch_cone_angle = ReadAngle(ini);
		}
		else if (ini.is_value("anti_cruise_missile_min_distance"))
		{
			block.anti_cruise_missile_min_distance = ini.get_value_float(0);
		}
		else if (ini.is_value("anti_cruise_missile_max_distance"))
		{
			block.anti_cruise_missile_max_distance = ini.get_value_float(0);
		}
		else if (ini.is_value("anti_cruise_missile_pre_fire_delay"))
		{
			block.anti_cruise_missile_pre_fire_delay = ini.get_value_float(0);
		}
		else if (ini.is_value("anti_cruise_missile_interval_time"))
		{
			block.anti_cruise_missile_interval_time = ini.get_value_float(0);
		}
	}
}

void ReadDamageReactionBlock(INI_Reader& ini, Personality::DamageReactionStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("evade_break_damage_trigger_percent"))
		{
			block.evade_break_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_dodge_more_damage_trigger_percent"))
		{
			block.evade_dodge_more_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("drop_mines_damage_trigger_percent"))
		{
			block.drop_mines_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("drop_mines_damage_trigger_time"))
		{
			block.drop_mines_damage_trigger_time = ini.get_value_float(0);
		}
		else if (ini.is_value("engine_kill_face_damage_trigger_percent"))
		{
			block.engine_kill_face_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("engine_kill_face_damage_trigger_time"))
		{
			block.engine_kill_face_damage_trigger_time = ini.get_value_float(0);
		}
		else if (ini.is_value("roll_damage_trigger_percent"))
		{
			block.roll_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("roll_damage_trigger_time"))
		{
			block.roll_damage_trigger_time = ini.get_value_float(0);
		}
		else if (ini.is_value("afterburner_damage_trigger_percent"))
		{
			block.afterburner_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("afterburner_damage_trigger_time"))
		{
			block.afterburner_damage_trigger_time = ini.get_value_float(0);
		}
		else if (ini.is_value("brake_reverse_damage_trigger_percent"))
		{
			block.brake_reverse_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("fire_guns_damage_trigger_percent"))
		{
			block.fire_guns_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("fire_guns_damage_trigger_time"))
		{
			block.fire_guns_damage_trigger_time = ini.get_value_float(0);
		}
		else if (ini.is_value("fire_missiles_damage_trigger_percent"))
		{
			block.fire_missiles_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("fire_missiles_damage_trigger_time"))
		{
			block.fire_missiles_damage_trigger_time = ini.get_value_float(0);
		}
	}
}

void ReadMissileReactionBlock(INI_Reader& ini, Personality::MissileReactionStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("evade_missile_distance"))
		{
			block.evade_missile_distance = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_break_missile_reaction_time"))
		{
			block.evade_break_missile_reaction_time = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_slide_missile_reaction_time"))
		{
			block.evade_slide_missile_reaction_time = ini.get_value_float(0);
		}
		else if (ini.is_value("evade_afterburn_missile_reaction_time"))
		{
			block.evade_afterburn_missile_reaction_time = ini.get_value_float(0);
		}
	}
}

void ReadCountermeasureBlock(INI_Reader& ini, Personality::CountermeasureUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("countermeasure_active_time"))
		{
			block.countermeasure_active_time = ini.get_value_float(0);
		}
		else if (ini.is_value("countermeasure_unactive_time"))
		{
			block.countermeasure_unactive_time = ini.get_value_float(0);
		}
	}
}

void ReadFormationBlock(INI_Reader& ini, Personality::FormationUseStruct& block, ID_String& nickname)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("force_attack_formation_active_time"))
		{
			block.force_attack_formation_active_time = ini.get_value_float(0);
		}
		else if (ini.is_value("force_attack_formation_unactive_time"))
		{
			block.force_attack_formation_unactive_time = ini.get_value_float(0);
		}
		else if (ini.is_value("break_formation_damage_trigger_percent"))
		{
			block.break_formation_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("break_formation_damage_trigger_time"))
		{
			block.break_formation_damage_trigger_time = ini.get_value_float(0);
		}
		else if (ini.is_value("break_apart_formation_damage_trigger_percent"))
		{
			block.break_apart_formation_damage_trigger_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("break_apart_formation_damage_trigger_time"))
		{
			block.break_apart_formation_damage_trigger_time = ini.get_value_float(0);
		}
		else if (ini.is_value("break_formation_missile_reaction_time"))
		{
			block.break_formation_missile_reaction_time = ini.get_value_float(0);
		}
		else if (ini.is_value("break_apart_formation_missile_reaction_time"))
		{
			block.break_apart_formation_missile_reaction_time = ini.get_value_float(0);
		}
		else if (ini.is_value("break_apart_formation_on_buzz_head_toward"))
		{
			block.break_apart_formation_on_buzz_head_toward = ReadBool(ini);
		}
		else if (ini.is_value("break_formation_on_buzz_head_toward_time"))
		{
			block.break_formation_on_buzz_head_toward_time = ini.get_value_float(0);
		}
		else if (ini.is_value("regroup_formation_on_buzz_head_toward"))
		{
			block.regroup_formation_on_buzz_head_toward = ReadBool(ini);
		}
		else if (ini.is_value("break_apart_formation_on_buzz_pass_by"))
		{
			block.break_apart_formation_on_buzz_pass_by = ReadBool(ini);
		}
		else if (ini.is_value("break_formation_on_buzz_pass_by_time"))
		{
			block.break_formation_on_buzz_pass_by_time = ini.get_value_float(0);
		}
		else if (ini.is_value("regroup_formation_on_buzz_pass_by"))
		{
			block.regroup_formation_on_buzz_pass_by = ReadBool(ini);
		}
		else if (ini.is_value("break_apart_formation_on_evade_dodge"))
		{
			block.break_apart_formation_on_evade_dodge = ReadBool(ini);
		}
		else if (ini.is_value("break_formation_on_evade_dodge_time"))
		{
			block.break_formation_on_evade_dodge_time = ini.get_value_float(0);
		}
		else if (ini.is_value("regroup_formation_on_evade_dodge"))
		{
			block.regroup_formation_on_evade_dodge = ReadBool(ini);
		}
		else if (ini.is_value("break_apart_formation_on_evade_break"))
		{
			block.break_apart_formation_on_evade_break = ReadBool(ini);
		}
		else if (ini.is_value("break_formation_on_evade_break_time"))
		{
			block.break_formation_on_evade_break_time = ini.get_value_float(0);
		}
		else if (ini.is_value("regroup_formation_on_evade_break"))
		{
			block.regroup_formation_on_evade_break = ReadBool(ini);
		}
		else if (ini.is_value("formation_exit_mode"))
		{
			// An unknown mode leaves the block's.
			FindName(FORMATION_EXIT_MODES, ini.get_value_string(), block.formation_exit_mode);
		}
		else if (ini.is_value("formation_exit_top_turn_break_away_throttle"))
		{
			block.formation_exit_top_turn_break_away_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("formation_exit_roll_outrun_throttle"))
		{
			block.formation_exit_roll_outrun_throttle = ini.get_value_float(0);
		}
		else if (ini.is_value("formation_exit_max_time"))
		{
			block.formation_exit_max_time = ini.get_value_float(0);
		}
		else if (ini.is_value("leader_makes_me_tougher"))
		{
			block.leader_makes_me_tougher = ReadBool(ini);
		}
	}
}

void ReadJobBlock(INI_Reader& ini, Personality::JobStruct& block, ID_String& nickname)
{
	int preferences = 0;				// the attack_preference lines read so far

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("loot_preference"))
		{
			block.loot_preference = ReadLootPreference(ini.get_value_string());
		}
		else if (ini.is_value("loot_flee_threshold"))
		{
			block.loot_flee_threshold = ReadToughness(ini);
		}
		else if (ini.is_value("flee_scene_threat_style"))
		{
			block.flee_scene_threat_style = ReadToughness(ini);
		}
		else if (ini.is_value("flee_when_hull_damaged_percent"))
		{
			block.flee_when_hull_damaged_percent = ini.get_value_float(0);
		}
		else if (ini.is_value("flee_when_leader_flees_style"))
		{
			block.flee_when_leader_flees_style = ReadBool(ini);
		}
		else if (ini.is_value("flee_no_weapons_style"))
		{
			block.flee_no_weapons_style = ReadBool(ini);
		}
		else if (ini.is_value("scene_toughness_threshold"))
		{
			block.scene_toughness_threshold = ReadToughness(ini);
		}
		else if (ini.is_value("target_toughness_preference"))
		{
			block.target_toughness_preference = ReadToughness(ini);
		}
		else if (ini.is_value("wait_for_leader_target"))
		{
			block.wait_for_leader_target = ReadBool(ini);
		}
		else if (ini.is_value("maximum_leader_target_distance"))
		{
			block.maximum_leader_target_distance = ini.get_value_float(0);
		}
		else if (ini.is_value("combat_drift_distance"))
		{
			// Known, but its value is not read.
		}
		else if (ini.is_value("attack_order"))
		{
			ReadAttackOrder(block, const_cast<char*>(ini.get_value_string()));
		}
		else if (ini.is_value("attack_preference"))
		{
			ReadAttackPreference(block, ini, preferences);
			preferences++;
		}
		else if (ini.is_value("attack_subtarget_order"))
		{
			ReadAttackSubtargetOrder(block, const_cast<char*>(ini.get_value_string()));
		}
		else if (ini.is_value("field_targeting"))
		{
			// Anything unknown is LOW_DENSITY.
			int targeting = 1;
			FindName(FIELD_TARGETINGS, ini.get_value_string(), targeting);
			block.field_targeting = targeting;
		}
		else if (ini.is_value("force_attack_formation"))
		{
			block.force_attack_formation = ReadBool(ini);
			block.force_attack_formation_used = true;
		}
		else if (ini.is_value("allow_player_targeting"))
		{
			block.allow_player_targeting = ReadBool(ini);
		}
	}
}
