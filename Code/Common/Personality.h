#pragma once

#ifndef PERSONALITY_H
#define PERSONALITY_H

#include "Common.h"

/*
 * Personality.h
 *
 * A ship's AI personality: the tuning values of its pilot, sixteen blocks
 * of them as a pilot file has them. The members are named after the pilot
 * file's keys that set them (the content's pilot loader); the constructors
 * set the defaults. Angles are in radians (the pilot file has degrees).
 * Each block is exported with its implicit assignment.
 */

namespace pub
{
	namespace AI
	{
		// The range get_range_threshold_value starts from.
		const float RANGE_THRESHOLD = 5000.0f;

		class COMMON_DEC Personality
		{
		public:
			// The five levels of scene_toughness_threshold,
			// target_toughness_preference, loot_flee_threshold and
			// flee_scene_threat_style (anything else in the pilot file is
			// EQUAL).
			enum TOUGHNESS_TYPE
			{
				EASIEST = 0,
				EASY = 1,
				EQUAL = 2,
				HARD = 3,
				HARDEST = 4,
			};

			struct COMMON_DEC BuzzHeadTowardUseStruct
			{
				BuzzHeadTowardUseStruct();

				float buzz_max_time_to_head_away;
				float buzz_head_toward_style_weight[3];					// straight_to, slide, waggle
				float buzz_min_distance_to_head_toward;
				float buzz_min_distance_to_head_toward_variance_percent;
				float buzz_head_toward_engine_throttle;
				float buzz_head_toward_turn_throttle;
				float buzz_head_toward_roll_throttle;
				bool buzz_head_toward_roll_flip_direction;
				float buzz_dodge_direction_weight[4];					// left, right, up, down
				float buzz_dodge_turn_throttle;
				float buzz_dodge_cone_angle;
				float buzz_dodge_cone_angle_variance_percent;
				float buzz_dodge_waggle_axis_cone_angle;
				float buzz_dodge_roll_angle;
				float buzz_dodge_interval_time;
				float buzz_dodge_interval_time_variance_percent;
				float buzz_slide_throttle;
				float buzz_slide_interval_time;
				float buzz_slide_interval_time_variance_percent;
			};

			struct COMMON_DEC BuzzPassByUseStruct
			{
				BuzzPassByUseStruct();

				float buzz_pass_by_style_weight[3];				// straight_by, break_away, engine_kill
				float buzz_distance_to_pass_by;
				float buzz_pass_by_time;
				bool buzz_drop_bomb_on_pass_by;
				float buzz_break_direction_weight[4];			// left, right, up, down
				float buzz_break_direction_cone_angle;
				float buzz_break_turn_throttle;
				float buzz_pass_by_roll_throttle;
			};

			struct COMMON_DEC CountermeasureUseStruct
			{
				CountermeasureUseStruct();

				float countermeasure_active_time;
				float countermeasure_unactive_time;
			};

			struct COMMON_DEC DamageReactionStruct
			{
				DamageReactionStruct();

				float evade_break_damage_trigger_percent;
				float evade_dodge_more_damage_trigger_percent;
				float drop_mines_damage_trigger_percent;
				float drop_mines_damage_trigger_time;
				float engine_kill_face_damage_trigger_percent;
				float engine_kill_face_damage_trigger_time;
				float roll_damage_trigger_percent;
				float roll_damage_trigger_time;
				float afterburner_damage_trigger_percent;
				float afterburner_damage_trigger_time;
				float brake_reverse_damage_trigger_percent;
				float fire_missiles_damage_trigger_percent;
				float fire_missiles_damage_trigger_time;
				float fire_guns_damage_trigger_percent;
				float fire_guns_damage_trigger_time;
				unsigned int unknown3C;		// copied, but set by neither the constructor nor the pilot loader
				unsigned int unknown40;
			};

			struct COMMON_DEC EngineKillUseStruct
			{
				EngineKillUseStruct();

				float engine_kill_search_time;
				float engine_kill_face_time;
				float engine_kill_use_afterburner;		// 0 or 1
				float engine_kill_afterburner_time;
				float engine_kill_max_target_distance;
			};

			struct COMMON_DEC EvadeBreakUseStruct
			{
				EvadeBreakUseStruct();

				float evade_break_time;
				float evade_break_interval_time;
				float evade_break_afterburner_delay;
				float evade_break_afterburner_delay_variance_percent;
				float evade_break_direction_weight[4];		// left, right, up, down
				float evade_break_roll_throttle;
				float evade_break_turn_throttle;
				float evade_break_style_weight[3];			// sideways, outrun, reverse
				float evade_break_attempt_reverse_time;
				float evade_break_reverse_distance;
			};

			struct COMMON_DEC EvadeDodgeUseStruct
			{
				EvadeDodgeUseStruct();

				float evade_activate_range;
				float evade_dodge_style_weight[4];			// waggle, waggle_random, slide, corkscrew
				float evade_dodge_cone_angle;
				float evade_dodge_cone_angle_variance_percent;
				float evade_dodge_waggle_axis_cone_angle;
				float evade_dodge_roll_angle;
				float evade_dodge_interval_time;
				float evade_dodge_interval_time_variance_percent;
				float evade_dodge_distance;
				float evade_dodge_time;
				float evade_dodge_slide_throttle;
				float evade_dodge_turn_throttle;
				float evade_dodge_corkscrew_turn_throttle;
				float evade_dodge_corkscrew_roll_throttle;
				bool evade_dodge_corkscrew_roll_flip_direction;
				float evade_dodge_direction_weight[4];		// left, right, up, down
			};

			struct COMMON_DEC FormationUseStruct
			{
				FormationUseStruct();

				float force_attack_formation_active_time;
				float force_attack_formation_unactive_time;
				float break_formation_damage_trigger_percent;
				float break_formation_damage_trigger_time;
				float break_apart_formation_damage_trigger_percent;
				float break_apart_formation_damage_trigger_time;
				float break_formation_missile_reaction_time;
				float break_apart_formation_missile_reaction_time;
				bool break_apart_formation_on_buzz_head_toward;
				float break_formation_on_buzz_head_toward_time;
				bool regroup_formation_on_buzz_head_toward;
				bool break_apart_formation_on_buzz_pass_by;
				float break_formation_on_buzz_pass_by_time;
				bool regroup_formation_on_buzz_pass_by;
				bool break_apart_formation_on_evade_dodge;
				float break_formation_on_evade_dodge_time;
				bool regroup_formation_on_evade_dodge;
				bool break_apart_formation_on_evade_break;
				float break_formation_on_evade_break_time;
				bool regroup_formation_on_evade_break;

				// break_away_from_center 0, break_away_from_center_afterburner 1,
				// brake_reverse 2, outrun 3, nothing 5
				int formation_exit_mode;
				float formation_exit_top_turn_break_away_throttle;
				float formation_exit_roll_outrun_throttle;
				float formation_exit_max_time;
				bool leader_makes_me_tougher;
			};

			struct COMMON_DEC GunUseStruct
			{
				GunUseStruct();

				int fire_style;							// "multiple" 0, anything else ("single") 1
				float gun_fire_interval_time;
				float gun_fire_interval_variance_percent;
				float gun_fire_burst_interval_time;
				float gun_fire_burst_interval_variance_percent;
				float gun_fire_no_burst_interval_time;
				float gun_fire_accuracy_cone_angle;
				float gun_fire_accuracy_power;
				float gun_fire_accuracy_power_npc;
				float gun_range_threshold;
				float gun_range_threshold_variance_percent;
				float gun_target_point_switch_time;
				float auto_turret_interval_time;
				float auto_turret_burst_interval_time;
				float auto_turret_no_burst_interval_time;
				float auto_turret_burst_interval_variance_percent;
			};

			// The [JobBlock] of the pilot file (the defaults in brackets).
			struct COMMON_DEC JobStruct
			{
				JobStruct();

				// One entry of attack_order.
				struct AttackOrder
				{
					int type;					// the target class (ANYTHING 11; 12 ends the list)
					float distance;
					unsigned int weapons;		// GUNS 1 | GUIDED 2 | UNGUIDED 4 | TORPEDO 8
				};

				int range_threshold;							// (0) 1 and 2 shorten get_range_threshold_value to 2/3 and 1/3; not loaded
				TOUGHNESS_TYPE scene_toughness_threshold;		// (EQUAL)
				TOUGHNESS_TYPE target_toughness_preference;		// (EQUAL)
				float combat_drift_distance;					// (10000; the pilot loader ignores the key)
				AttackOrder attack_order[13];					// ({ ANYTHING, 5000, 15 }, then the end)

				// GUNS 0, TURRETS 1, LAUNCHERS 2, TOWERS 3, ENGINES 4, HULL 5,
				// ANYTHING 6; 7 ends the list (6, 7)
				int attack_subtarget_order[8];
				bool wait_for_leader_target;					// (not set)
				float maximum_leader_target_distance;			// (5000)
				int field_targeting;							// NEVER 0, LOW_DENSITY 1, HIGH_DENSITY 2, ALWAYS 3 (3)
				int loot_preference;							// LT_COMMODITIES 1 | LT_EQUIPMENT 2 | LT_POTIONS 4 (0)
				TOUGHNESS_TYPE loot_flee_threshold;				// (EQUAL)
				int wanted_good_count;							// (0) the number of wanted_goods
				unsigned int wanted_goods[16];					// the commodities looted (none: any; neither set nor loaded)
				TOUGHNESS_TYPE flee_scene_threat_style;			// (HARD)
				float flee_when_hull_damaged_percent;			// (0)
				bool flee_when_leader_flees_style;				// (true)
				bool flee_no_weapons_style;						// (true)
				bool allow_player_targeting;					// (true)
				float scan_chance;								// the chance of a cargo scan (SCAN_CHANCE_DEFAULT -1: the faction's)
				bool force_attack_formation;					// (false)
				bool force_attack_formation_used;				// (false; the loader sets it with the key)
			};

			struct COMMON_DEC MineUseStruct
			{
				MineUseStruct();

				float mine_launch_interval;
				float mine_launch_cone_angle;
				float mine_launch_range;
			};

			struct COMMON_DEC MissileReactionStruct
			{
				MissileReactionStruct();

				float evade_break_missile_reaction_time;
				float evade_slide_missile_reaction_time;
				float evade_afterburn_missile_reaction_time;
				float evade_missile_distance;
			};

			struct COMMON_DEC MissileUseStruct
			{
				MissileUseStruct();

				float missile_launch_range;
				bool missile_launch_allow_out_of_range;
				float missile_launch_interval_time;
				float missile_launch_interval_variance_percent;
				float missile_launch_cone_angle;
				float anti_cruise_missile_min_distance;
				float anti_cruise_missile_max_distance;
				float anti_cruise_missile_pre_fire_delay;
				float anti_cruise_missile_interval_time;
			};

			struct COMMON_DEC RepairUseStruct
			{
				RepairUseStruct();

				float use_shield_repair_pre_delay;
				float use_shield_repair_at_damage_percent;
				float use_shield_repair_post_delay;
				float use_hull_repair_pre_delay;
				float use_hull_repair_at_damage_percent;
				float use_hull_repair_post_delay;
			};

			struct COMMON_DEC StrafeUseStruct
			{
				StrafeUseStruct();

				float strafe_run_away_distance;
				float strafe_attack_throttle;
				float strafe_turn_throttle;
			};

			struct COMMON_DEC TrailUseStruct
			{
				TrailUseStruct();

				float trail_lock_cone_angle;
				float trail_break_time;
				float trail_min_no_lock_time;
				float trail_break_roll_throttle;
				bool trail_break_afterburner;
				float trail_max_turn_throttle;
				float trail_distance;
			};

			Personality();

			// RANGE_THRESHOLD, shortened to 2/3 or 1/3 by the job's
			// range_threshold (1 or 2).
			float get_range_threshold_value()
			{
				if (job.range_threshold == 1)
				{
					return static_cast<float>(RANGE_THRESHOLD * (2.0 / 3.0));
				}
				if (job.range_threshold == 2)
				{
					return static_cast<float>(RANGE_THRESHOLD * (1.0 / 3.0));
				}
				return RANGE_THRESHOLD;
			}

			// The share of a scene's toughness a level stands for.
			float get_toughness_ratio(TOUGHNESS_TYPE toughness)
			{
				switch (toughness)
				{
				case EASIEST:
					return 0.15f;
				case EASY:
					return 0.35f;
				case EQUAL:
					return 0.65f;
				case HARD:
					return 0.85f;
				case HARDEST:
					return 1.0f;
				}
				return 0.5f;
			}

			static const float SCAN_CHANCE_DEFAULT;

			EvadeDodgeUseStruct evade_dodge;
			EvadeBreakUseStruct evade_break;
			BuzzHeadTowardUseStruct buzz_head_toward;
			BuzzPassByUseStruct buzz_pass_by;
			TrailUseStruct trail;
			StrafeUseStruct strafe;
			EngineKillUseStruct engine_kill;
			RepairUseStruct repair;
			GunUseStruct gun;
			MineUseStruct mine;
			MissileUseStruct missile;
			DamageReactionStruct damage_reaction;
			MissileReactionStruct missile_reaction;
			CountermeasureUseStruct countermeasure;
			FormationUseStruct formation;
			JobStruct job;
		};
	}
}

#endif // PERSONALITY_H
