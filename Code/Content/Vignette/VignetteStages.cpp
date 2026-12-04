#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <algorithm>

#include <Common/Common.h>

#include "ContentInternal.h"
#include "Vignette/Vignette.h"

/*
 * VignetteStages.cpp
 *
 * The stages of the generator: the kind of the mission, then the decisions
 * of a destroy solars mission or an assassination, and the battle
 * description they create - its solars (a solar formation of killable
 * solars) and its waves of ships.
 */

namespace
{
	// The pilots of a vignette solar by its level.
	const char* const SOLAR_PILOTS[4] =
	{
		"pilot_rm_solar_easiest",
		"pilot_rm_solar_easy",
		"pilot_rm_solar_hard",
		"pilot_rm_solar_hardest",
	};

	// The attitude of a vignette solar to the players.
	const float SOLAR_ATTITUDE = -0.9f;

	// How far from the mission's position the pre battle is (a ring 500 m
	// wide, 300 m high).
	const float PRE_BATTLE_DISTANCE = 6000.0f;

	// The names of the vignette objects.
	int s_ship_count = 0;
	int s_solar_count = 0;

	// The decision node of a stage that branches.
	const unsigned int NODE_BRANCH = CreateID("branch");

	// A wave of escorts: at least one ship (of rank 1 if it has none).
	VignetteWave EscortWave(const VignetteWave& wave)
	{
		VignetteWave escort = wave;
		if (wave.choice.count == 0)
		{
			if (wave.choice.rank == 0)
			{
				escort.choice.rank = 1;
			}
			escort.choice.count = 1;
		}
		return escort;
	}

	// Adds the faction's fighters of the choice's rank to a group, as far as
	// the faction's "fighters" formation has room; the first one carries the
	// loot ('first_flags', 'first_role'; the assassination target gets
	// 'name'). False if no ship arch fits ('exact_rank': one of the rank or the
	// next).
	bool AddVignetteShips(EncounterShipGroup& group, unsigned int faction, const VignetteShipChoice& choice,
		unsigned int first_flags, unsigned int flags, int first_role, int role, const EncounterObjectPart* loot,
		const NpcRepInfo* name, bool exact_rank)
	{
		if (choice.count == 0)
		{
			return false;
		}

		const FactionProps* props = FindFactionProps(faction);
		if (props == nullptr)
		{
			return false;
		}
		props->get_formation(SHIPCLASS_FIGHTERS, group.formation.id);
		const Formation* formation = FindFormation(group.formation.id);
		if (formation == nullptr)
		{
			return false;
		}
		int room = static_cast<int>(formation->positions.size());

		VectorSet<unsigned int> classes;
		classes.insert(SHIPCLASS_CLASS_FIGHTER);

		char rank[8];
		if (choice.rank == 0)
		{
			strcpy(rank, "D1");
		}
		else
		{
			sprintf(rank, "D%d", choice.rank);
		}
		classes.insert(CreateID(rank));

		const NpcShipArch* arch = PickNpcShipArch(faction, classes, -1);
		if (arch == nullptr)
		{
			return false;
		}
		if (exact_rank && (choice.rank == 0 || abs(arch->level - choice.rank) >= 2))
		{
			return false;
		}

		EncounterShipSpawn ship;
		ship.random_name = true;
		ship.npc.affiliation = faction;
		ship.npc.npc_ship_arch = arch->nickname;

		for (int i = 0; i < choice.count; i++)
		{
			if (room-- <= 0)
			{
				break;
			}

			if (i == 0)
			{
				if (loot != nullptr)
				{
					ship.parts.push_back(*loot);
				}
				ship.flags = first_flags;
				ship.role = first_role;
				if (first_role == SHIP_ROLE_BIG)
				{
					// The target keeps the name it was given.
					ship.random_name = false;
					ship.name = name;
				}
			}
			else
			{
				ship.parts.clear();
				ship.flags = flags;
				ship.role = role;
				ship.random_name = true;
				ship.name = nullptr;
			}

			char nickname[32];
			sprintf(nickname, "Vignette_ship_%X", s_ship_count++);
			ship.nickname = nickname;
			group.ships.push_back(ship);
		}

		return true;
	}

	// A solar group for each entry of the formation of a killable solar's
	// kind, until the weights reach 'amount'. The solars of the kinds
	// 'kill_big' / 'kill_defensive' (0 / 1) are objectives; the others are
	// not invincible either.
	void AddSolarGroups(const VignetteParams& params, unsigned int faction, float amount,
		const SolarFormation& formation, const std::vector<std::pair<const KillableSolar*, float>>& solars,
		bool kill_big, bool kill_defensive, std::list<EncounterSolarGroup>& groups)
	{
		const int count = formation.get_count();
		float total = 0.0f;

		for (const std::pair<const KillableSolar*, float>& choice : solars)
		{
			const KillableSolar* solar = choice.first;
			const float weight = choice.second;
			float sum = 0.0f;

			unsigned int flags = 0;
			if ((solar->kind == 0 && kill_big) || (solar->kind == 1 && kill_defensive))
			{
				flags = OBJECT_TARGET;
			}

			for (int i = 0; i < count; i++)
			{
				const SolarFormationEntry* entry = formation.get_entry(i);
				if (static_cast<unsigned int>(solar->kind) == entry->kind && (sum == 0.0f || total < amount))
				{
					EncounterSolarGroup group;

					char nickname[32];
					sprintf(nickname, "Vignette_solar_%X", s_solar_count++);
					group.name = nickname;
					group.faction = faction;
					group.transform.translation = params.position + entry->xform.translation;
					group.transform.set_orientation(entry->xform.get_orientation());
					group.archetype = solar->archetype;
					group.loadout = solar->loadout;

					// Its level in the solar's difficulty range picks its pilot
					// and its hit points.
					float level = (weight - solar->min_difficulty) / (solar->max_difficulty - solar->min_difficulty);
					if (level >= 0.999f)
					{
						level = 0.999f;
					}
					const unsigned int pilot = CreateID(SOLAR_PILOTS[static_cast<int>(solar->pilot_choices * level)]);
					LoadPilotPersonality(pilot, group.personality);
					group.has_pilot = true;
					group.attitude = SOLAR_ATTITUDE;
					group.system = params.system;
					group.flags = flags;
					group.hit_points = static_cast<int>((solar->max_hit_points - solar->min_hit_points) * level +
						solar->min_hit_points);
					group.kind = solar->kind;
					group.solar = solar;
					sum += weight;
					groups.push_back(group);
				}

				if (sum + total >= amount)
				{
					break;
				}
			}

			total += sum;
		}
	}

	// The critical loot's goal of an assassination.
	int CriticalLootGoal(bool bring_back, bool tractor_in, bool destroy)
	{
		if (bring_back)
		{
			return LOOT_GOAL_RETURN;
		}
		if (tractor_in)
		{
			return LOOT_GOAL_TRACTOR;
		}
		return destroy ? LOOT_GOAL_DESTROY : 0;
	}
}

bool CreateVignetteWave(const VignetteParams& params, BattleShipSpawner& spawner, const VignetteWave& wave,
	const Vector& position, bool friendly, const NpcRepInfo* name)
{
	spawner.active = true;

	const unsigned int faction = friendly ? params.offer_group : params.enemy_group;

	spawner.groups.push_back(EncounterShipGroup());
	EncounterShipGroup& group = spawner.groups.back();
	group.required = wave.required;
	group.ends_ship_objectives = wave.ends_ship_objectives;
	group.spawn_kind = wave.spawn_kind;
	group.spawn_value = wave.spawn_value;
	group.transform.translation = position;
	group.attitude = friendly ? 0.9f : -0.9f;
	group.system = GetSystemInfo(params.system);

	// The objectives: every ship of a must-kill wave, the target alone of the
	// target's wave.
	unsigned int first_flags = 0;
	unsigned int flags = 0;
	if (wave.must_kill)
	{
		first_flags = OBJECT_TARGET;
		flags = OBJECT_TARGET;
	}
	if (wave.target)
	{
		first_flags = OBJECT_TARGET;
		flags = 0;
	}

	// The critical loot, or perhaps bonus loot (none if the enemy group has
	// none for the difficulty).
	const BonusLoot* bonus = nullptr;
	if (!wave.critical_loot && RandomFraction() < GetBonusLootChance())
	{
		bonus = PickBonusLoot(params.enemy_group, params.difficulty);
	}

	EncounterObjectPart part;
	EncounterObjectPart* loot = nullptr;
	if (wave.critical_loot || bonus != nullptr)
	{
		part.loot.canAITractor = false;
		if (wave.critical_loot)
		{
			const VignetteCriticalLoot* critical = FindCriticalLoot(faction, wave.loot);
			if (critical == nullptr)
			{
				return false;
			}
			part.kind = PART_CRITICAL_LOOT;
			part.critical_loot = critical;
			part.goal = wave.loot;
			part.loot.archID = critical->archetype;
			part.loot.count = 1;
			loot = &part;
		}
		else if (const BonusLoot* bonus = PickBonusLoot(params.enemy_group, params.difficulty))
		{
			part.kind = PART_BONUS_LOOT;
			part.critical_loot = nullptr;
			part.goal = 0;
			part.loot.archID = bonus->archetype;
			part.loot.count = static_cast<int>(RandomRange(bonus->min_count, bonus->max_count));
			loot = &part;
		}

		part.rel_pos = true;
		part.loot.system = params.system;
		part.loot.hitPtsPercentage = static_cast<float>(RandomFraction()) * 0.7f + 0.3f;
		part.rel_offset.zero();
	}

	const int first_role = wave.target ? SHIP_ROLE_BIG : SHIP_ROLE_DEFENSIVE;
	return AddVignetteShips(group, faction, wave.choice, first_flags, flags, first_role, SHIP_ROLE_DEFENSIVE, loot, name,
		!friendly);
}

// ---- The first stage --------------------------------------------------------

bool VignetteStage::decided()
{
	return destroy_solars || assassinate || destroy_ships || loot_item;
}

// The kind of the mission.
bool VignetteStage::select(const VignetteNode& node, bool branch)
{
	static const unsigned int RANDOM_MISSION = CreateID("random_mission");
	static const unsigned int DESTROY_SOLARS = CreateID("destroy_solars_mission");
	static const unsigned int ASSASSINATE = CreateID("assassinate_mission");
	static const unsigned int DESTROY_SHIPS = CreateID("destroy_ships_mission");
	static const unsigned int LOOT_ITEM = CreateID("loot_item_mission");

	if (!branch)
	{
		return false;
	}

	const unsigned int id = node.nickname.id;
	if (id == RANDOM_MISSION)
	{
		random_mission = true;
	}
	else if (id == DESTROY_SOLARS)
	{
		destroy_solars = true;
	}
	else if (id == ASSASSINATE)
	{
		assassinate = true;
	}
	else if (id == DESTROY_SHIPS)
	{
		destroy_ships = true;
	}
	else if (id == LOOT_ITEM)
	{
		loot_item = true;
	}
	else
	{
		return false;
	}
	return true;
}

VignetteStage* VignetteStage::next()
{
	if (destroy_solars)
	{
		return new VignetteDestroySolarsStage(*this);
	}
	if (assassinate)
	{
		return new VignetteAssassinateStage(*this);
	}
	if (destroy_ships || loot_item)
	{
		return new VignetteFinalStage();
	}
	return nullptr;
}

// The first stage creates nothing.
bool VignetteStage::create(const VignetteParams& params, RefPtr<EncounterDesc>& desc)
{
	desc.release();
	return false;
}

// The objectives every kind of mission has.
bool VignetteStage::has_objective(int type)
{
	switch (type)
	{
	case OBJECTIVE_GUIDE_TO_PRE_BATTLE:
	case OBJECTIVE_GUIDE_TO_MAIN_BATTLE:
	case OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE:
	case OBJECTIVE_RETURN_TO_BATTLE:
	case OBJECTIVE_DESTROY_LOOT:
	case OBJECTIVE_TRACTOR_LOOT:
	case OBJECTIVE_RETURN_LOOT:
	case OBJECTIVE_JETTISON_LOOT:
		return true;
	}
	return false;
}

// ---- Destroy solars ---------------------------------------------------------

void VignetteDestroySolarsStage::clear()
{
	big_solar = false;
	pk_big_solar = false;
	defensive_solars = false;
	pk_defensive_solars = false;
	cavalry = false;
	hostile_ships = false;
	pk_hostile_ships = false;
	hostile_ships_at_installation = false;
	hostile_ships_after_30_s = false;
	hostile_waves = false;
	friendly_ships = false;
	friendly_ships_at_installation = false;
	friendly_ships_after_30_s = false;
	friendly_waves = false;
}

bool VignetteDestroySolarsStage::select(const VignetteNode& node, bool branch)
{
	static const struct
	{
		unsigned int id;
		bool VignetteDestroySolarsStage::* flag;
	} DECISIONS[] =
	{
		{ CreateID("big_solar"), &VignetteDestroySolarsStage::big_solar },
		{ CreateID("pk_big_solar"), &VignetteDestroySolarsStage::pk_big_solar },
		{ CreateID("defensive_solars"), &VignetteDestroySolarsStage::defensive_solars },
		{ CreateID("pk_defensive_solars"), &VignetteDestroySolarsStage::pk_defensive_solars },
		{ CreateID("cavalry"), &VignetteDestroySolarsStage::cavalry },
		{ CreateID("hostile_ships"), &VignetteDestroySolarsStage::hostile_ships },
		{ CreateID("pk_hostile_ships"), &VignetteDestroySolarsStage::pk_hostile_ships },
		{ CreateID("hostile_ships_at_installation"), &VignetteDestroySolarsStage::hostile_ships_at_installation },
		{ CreateID("hostile_ships_after_30_s"), &VignetteDestroySolarsStage::hostile_ships_after_30_s },
		{ CreateID("hostile_waves"), &VignetteDestroySolarsStage::hostile_waves },
		{ CreateID("friendly_ships"), &VignetteDestroySolarsStage::friendly_ships },
		{ CreateID("friendly_ships_at_installation"), &VignetteDestroySolarsStage::friendly_ships_at_installation },
		{ CreateID("friendly_ships_after_30_s"), &VignetteDestroySolarsStage::friendly_ships_after_30_s },
		{ CreateID("friendly_waves"), &VignetteDestroySolarsStage::friendly_waves },
	};

	if (!branch)
	{
		return false;
	}

	for (const auto& decision : DECISIONS)
	{
		if (node.nickname.id == decision.id)
		{
			this->*decision.flag = true;
			return true;
		}
	}
	return node.nickname.id == NODE_BRANCH;
}

VignetteStage* VignetteDestroySolarsStage::next()
{
	if (cavalry)
	{
		return new VignetteCavalryStage();
	}
	return nullptr;
}

// The battle: the solars, the hostile ships at the installation, after 30 s
// and in waves, and the friendly ships.
bool VignetteDestroySolarsStage::create(const VignetteParams& params, RefPtr<EncounterDesc>& desc)
{
	// (The new description's own reference goes: the RefPtr holds it.)
	RefPtr<BattleEncounterDesc> battle(new BattleEncounterDesc(1));
	battle->Release();
	battle->spawner.active = true;
	battle->mission_type = 1;

	bool ok = create_solars(params, battle->main_solars);

	const Vector position = params.position;
	BattleShipSpawner& spawner = battle->main_battle;
	spawner.position = position;

	// The hostile waves share the difficulty (the endless waves count half).
	const float waves = (hostile_ships_at_installation + hostile_ships_after_30_s) + hostile_waves * 0.5f;
	const float difficulty = 0.6f / (std::max)(1.0f, waves) * params.difficulty;
	const float half = difficulty * 0.5f;

	if (hostile_ships_at_installation)
	{
		VignetteWave wave;
		wave.required = pk_hostile_ships;
		wave.must_kill = pk_hostile_ships;
		PickShipChoice(wave.choice, difficulty, params.enemy_group);
		ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
	}

	if (friendly_ships_at_installation)
	{
		VignetteWave wave;
		wave.spawn_kind = SPAWN_AFTER_START;
		wave.spawn_value = 1;
		PickShipChoice(wave.choice, half, params.offer_group);
		ok &= CreateVignetteWave(params, spawner, EscortWave(wave), position, true, nullptr);
	}

	if (hostile_ships_after_30_s)
	{
		VignetteWave wave;
		wave.required = pk_hostile_ships;
		wave.must_kill = pk_hostile_ships;
		if (hostile_ships_at_installation)
		{
			wave.spawn_kind = SPAWN_SHIPS_LEFT;
			wave.spawn_value = 1;
		}
		else
		{
			wave.spawn_kind = SPAWN_AFTER_START;
			wave.spawn_value = 8;
		}
		PickShipChoice(wave.choice, difficulty, params.enemy_group);
		ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
	}

	if (friendly_ships_after_30_s)
	{
		VignetteWave wave;
		wave.spawn_kind = SPAWN_AFTER_START;
		wave.spawn_value = 9;
		PickShipChoice(wave.choice, half, params.offer_group);
		ok &= CreateVignetteWave(params, spawner, EscortWave(wave), position, true, nullptr);
	}

	if (hostile_waves)
	{
		VignetteWave wave;
		wave.must_kill = pk_hostile_ships;
		if ((hostile_ships_at_installation || hostile_ships_after_30_s) && rand() % 2 != 0)
		{
			wave.spawn_kind = SPAWN_SHIPS_LEFT;
			wave.spawn_value = 1;
		}
		else
		{
			wave.spawn_kind = SPAWN_AFTER_START;
			wave.spawn_value = 240;
		}
		PickShipChoice(wave.choice, difficulty, params.enemy_group);
		ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
	}

	desc = battle;
	return ok;
}

bool VignetteDestroySolarsStage::has_objective(int type)
{
	switch (type)
	{
	case OBJECTIVE_GUIDE_TO_PRE_BATTLE:
		return false;
	case OBJECTIVE_KILL_BIG_SOLAR:
		return pk_big_solar;
	case OBJECTIVE_KILL_OTHER_SOLARS:
		return pk_defensive_solars;
	case OBJECTIVE_MB_KILL_SHIPS:
		return pk_hostile_ships;
	case OBJECTIVE_MB_DONT_KILL_SHIPS:
		return !pk_hostile_ships;
	}
	return VignetteStage::has_objective(type);
}

// Each kind's share of the difficulty is smaller when there are ships at the
// installation or solars of the other kind.
bool VignetteDestroySolarsStage::create_solars(const VignetteParams& params, MainBattleSolarSpawner& spawner)
{
	spawner.position = params.position;
	spawner.active = true;

	VectorSet<unsigned int> kinds;
	if (big_solar)
	{
		kinds.insert(0);
	}
	if (defensive_solars)
	{
		kinds.insert(1);
	}

	const SolarFormation* formation = PickSolarFormation(kinds);
	if (formation == nullptr)
	{
		return false;
	}

	unsigned long zone;
	pub::System::GetNestedProperties(params.system, params.position, zone);

	std::vector<std::pair<const KillableSolar*, float>> solars;
	for (unsigned int kind : kinds)
	{
		float difficulty = params.difficulty;
		switch (kind)
		{
		case 0:
			if (hostile_ships_at_installation)
			{
				difficulty *= 0.4f;
			}
			if (defensive_solars)
			{
				difficulty *= 0.6f;
			}
			break;
		case 1:
			if (hostile_ships_at_installation)
			{
				difficulty *= 0.4f;
			}
			if (big_solar)
			{
				difficulty *= 1.0f - 0.6f;
			}
			break;
		}

		const KillableSolar* solar = PickKillableSolar(params.enemy_group, kind, zone, difficulty);
		if (solar == nullptr)
		{
			return false;
		}
		solars.push_back(std::pair<const KillableSolar*, float>(solar, difficulty));
	}

	AddSolarGroups(params, params.enemy_group, params.difficulty, *formation, solars, pk_big_solar, pk_defensive_solars,
		spawner.groups);
	return true;
}

// ---- Assassinate ------------------------------------------------------------

void VignetteAssassinateStage::clear()
{
	assassinate_ship = false;
	assassinate_solar = false;
	target_drops_critical_loot = false;
	bring_back_loot = false;
	tractor_in_loot = false;
	destroy_loot = false;
	target_spawns_with_wave = false;
	pre_battle = false;
	target_spawns_at_pre_battle = false;
	pre_battle_non_target_wave = false;
	pre_battle_wave_runs = false;
	pk_pre_battle_wave = false;
	target_runs_to_main_battle = false;
	main_battle = false;
	defensive_solars_at_main_battle = false;
	target_spawns_at_main_battle = false;
	main_battle_non_target_wave = false;
	wave_just_after_main_battle_starts = false;
	continuous_reenforcements = false;
	pk_all_ships = false;
	pre_battle_wave_1 = false;
	pre_battle_wave_2 = false;
	main_battle_wave_1 = false;
	main_battle_wave_2 = false;
	friendly_ships_at_main_battle = false;
	friendly_ships_after_30_s = false;
	friendly_ships_come_in_to_whoop_up = false;
}

bool VignetteAssassinateStage::select(const VignetteNode& node, bool branch)
{
	static const struct
	{
		unsigned int id;
		bool VignetteAssassinateStage::* flag;
	} DECISIONS[] =
	{
		{ CreateID("assassinate_ship"), &VignetteAssassinateStage::assassinate_ship },
		{ CreateID("assassinate_solar"), &VignetteAssassinateStage::assassinate_solar },
		{ CreateID("target_drops_critical_loot"), &VignetteAssassinateStage::target_drops_critical_loot },
		{ CreateID("bring_back_loot"), &VignetteAssassinateStage::bring_back_loot },
		{ CreateID("tractor_in_loot"), &VignetteAssassinateStage::tractor_in_loot },
		{ CreateID("destroy_loot"), &VignetteAssassinateStage::destroy_loot },
		{ CreateID("target_spawns_with_wave"), &VignetteAssassinateStage::target_spawns_with_wave },
		{ CreateID("pre_battle"), &VignetteAssassinateStage::pre_battle },
		{ CreateID("target_spawns_at_pre_battle"), &VignetteAssassinateStage::target_spawns_at_pre_battle },
		{ CreateID("pre_battle_non_target_wave"), &VignetteAssassinateStage::pre_battle_non_target_wave },
		{ CreateID("pre_battle_wave_runs"), &VignetteAssassinateStage::pre_battle_wave_runs },
		{ CreateID("pk_pre_battle_wave"), &VignetteAssassinateStage::pk_pre_battle_wave },
		{ CreateID("target_runs_to_main_battle"), &VignetteAssassinateStage::target_runs_to_main_battle },
		{ CreateID("main_battle"), &VignetteAssassinateStage::main_battle },
		{ CreateID("defensive_solars_at_main_battle"), &VignetteAssassinateStage::defensive_solars_at_main_battle },
		{ CreateID("target_spawns_at_main_battle"), &VignetteAssassinateStage::target_spawns_at_main_battle },
		{ CreateID("main_battle_non_target_wave"), &VignetteAssassinateStage::main_battle_non_target_wave },
		{ CreateID("wave_just_after_main_battle_starts"),
			&VignetteAssassinateStage::wave_just_after_main_battle_starts },
		{ CreateID("continuous_reenforcements"), &VignetteAssassinateStage::continuous_reenforcements },
		{ CreateID("pk_all_ships"), &VignetteAssassinateStage::pk_all_ships },
		{ CreateID("pre_battle_wave_1"), &VignetteAssassinateStage::pre_battle_wave_1 },
		{ CreateID("pre_battle_wave_2"), &VignetteAssassinateStage::pre_battle_wave_2 },
		{ CreateID("main_battle_wave_1"), &VignetteAssassinateStage::main_battle_wave_1 },
		{ CreateID("main_battle_wave_2"), &VignetteAssassinateStage::main_battle_wave_2 },
		{ CreateID("friendly_ships_at_main_battle"), &VignetteAssassinateStage::friendly_ships_at_main_battle },
		{ CreateID("friendly_ships_after_30_s"), &VignetteAssassinateStage::friendly_ships_after_30_s },
		{ CreateID("friendly_ships_come_in_to_whoop_up"),
			&VignetteAssassinateStage::friendly_ships_come_in_to_whoop_up },
	};

	if (!branch)
	{
		return false;
	}

	for (const auto& decision : DECISIONS)
	{
		if (node.nickname.id == decision.id)
		{
			this->*decision.flag = true;
			return true;
		}
	}
	return node.nickname.id == NODE_BRANCH;
}

// The battles: the target (a named NPC of the enemy for a ship), the pre
// battle and the main battle; the waves share the difficulty.
bool VignetteAssassinateStage::create(const VignetteParams& params, RefPtr<EncounterDesc>& desc)
{
	// (The new description's own reference goes: the RefPtr holds it.)
	RefPtr<BattleEncounterDesc> battle(new BattleEncounterDesc(assassinate_ship ? 2 : 3));
	battle->Release();
	battle->spawner.active = true;

	if (assassinate_ship)
	{
		if (bring_back_loot)
		{
			battle->mission_type = 4;
		}
		else if (tractor_in_loot)
		{
			battle->mission_type = 5;
		}
		else if (destroy_loot)
		{
			battle->mission_type = 3;
		}
		else
		{
			battle->mission_type = 2;
		}
	}
	else
	{
		battle->mission_type = 0;
	}

	VignetteParams local = params;
	if (target_drops_critical_loot && bring_back_loot)
	{
		local.difficulty *= 0.9f;
	}

	if (assassinate_ship)
	{
		// The target is a man of the enemy with a name.
		const FactionNames* names = FindFactionNames(local.enemy_group);
		if (names->male_names.empty())
		{
			return false;
		}
		battle->npc.gender = 1;
		if (!CreateNpcName(local.enemy_group, NpcNameInfo(), battle->npc, true))
		{
			return false;
		}
	}

	int pre_waves = 0;
	if (pre_battle)
	{
		if (pk_all_ships)
		{
			pre_waves = pre_battle_wave_2 + 1;
		}
		else
		{
			pre_waves = pre_battle_non_target_wave + target_spawns_at_pre_battle;
		}
	}

	int main_waves;
	if (pk_all_ships)
	{
		main_waves = continuous_reenforcements + main_battle_wave_2 * 2;
	}
	else
	{
		main_waves = continuous_reenforcements + wave_just_after_main_battle_starts + main_battle_non_target_wave +
			target_spawns_at_main_battle;
	}

	const int waves = pre_waves + main_waves;
	float difficulty = 0.0f;
	if (waves != 0)
	{
		difficulty = local.difficulty / ((waves + 1.0f) * 0.5f);
	}

	bool ok = true;
	if (pre_battle)
	{
		ok &= create_pre_battle(local, battle->pre_battle, difficulty, &battle->npc);
	}
	ok &= create_main_battle(local, battle->main_battle, difficulty, battle->main_solars, &battle->npc);

	desc = battle;
	return ok;
}

bool VignetteAssassinateStage::has_objective(int type)
{
	switch (type)
	{
	case OBJECTIVE_GUIDE_TO_PRE_BATTLE:
	case OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE:
	case OBJECTIVE_PB_KILL_SHIPS:
		return pre_battle;
	case OBJECTIVE_KILL_BIG_SOLAR:
	case OBJECTIVE_KILL_OTHER_SOLARS:
	case OBJECTIVE_PB_DONT_KILL_SHIPS:
	case OBJECTIVE_MB_DONT_KILL_SHIPS:
		return false;
	case OBJECTIVE_PB_KILL_BIG_SHIPS:
		return target_spawns_at_pre_battle;
	case OBJECTIVE_MB_KILL_SHIPS:
		return target_spawns_at_main_battle && main_battle_non_target_wave;
	case OBJECTIVE_MB_KILL_BIG_SHIPS:
		return target_spawns_at_main_battle;
	}
	return VignetteStage::has_objective(type);
}

// One to three defensive solars sharing a quarter of the difficulty.
bool VignetteAssassinateStage::add_defensive_solars(const VignetteParams& params, MainBattleSolarSpawner& spawner)
{
	const int count = rand() * 3 / 0x8000 + 1;

	spawner.active = true;
	spawner.position = params.position;

	VectorSet<unsigned int> kinds;
	kinds.insert(1);

	const SolarFormation* formation = PickSolarFormation(kinds);
	if (formation == nullptr)
	{
		return false;
	}

	unsigned long zone;
	pub::System::GetNestedProperties(params.system, params.position, zone);

	const float amount = params.difficulty * 0.25f;
	const float weight = amount / count;
	const KillableSolar* solar = PickKillableSolar(params.enemy_group, 1, zone, weight);
	if (solar == nullptr)
	{
		return false;
	}

	std::vector<std::pair<const KillableSolar*, float>> solars;
	solars.push_back(std::pair<const KillableSolar*, float>(solar, weight));
	AddSolarGroups(params, params.enemy_group, amount, *formation, solars, false, false, spawner.groups);
	return true;
}

// The pre battle, in a ring 6 km around the mission's position: its waves and
// what ends it (PreBattleSpawner::end_kind: the ships that run are down to
// one, or the target is hit - 99 % health).
bool VignetteAssassinateStage::create_pre_battle(const VignetteParams& params, PreBattleSpawner& spawner,
	float difficulty, const NpcRepInfo* name)
{
	bool ok = true;
	int end_kind = 0;
	int end_value = -1;
	const Vector position = params.position +
		random_inside_ring(PRE_BATTLE_DISTANCE, PRE_BATTLE_DISTANCE - 500.0f, 300.0f);

	spawner.position = position;

	if (pk_all_ships)
	{
		if (pre_battle_wave_runs)
		{
			end_kind = 2;
			end_value = 1;
		}

		VignetteWave wave(true, false, true, false, false);
		PickShipChoice(wave.choice, difficulty, params.enemy_group);
		ok = CreateVignetteWave(params, spawner, wave, position, false, nullptr);

		if (pre_battle_wave_2)
		{
			wave.spawn_kind = SPAWN_SHIPS_LEFT;
			wave.spawn_value = 1;
			PickShipChoice(wave.choice, difficulty, params.enemy_group);
			ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
		}
	}
	else
	{
		if (pre_battle_non_target_wave)
		{
			VignetteWave wave(true, false, true, false, false);
			if (!target_spawns_at_pre_battle)
			{
				if (pre_battle_wave_runs)
				{
					end_kind = 2;
					end_value = 1;
				}
				else
				{
					end_kind = 0;
				}
			}
			PickShipChoice(wave.choice, difficulty, params.enemy_group);
			ok = CreateVignetteWave(params, spawner, wave, position, false, nullptr);
		}

		if (target_spawns_at_pre_battle)
		{
			VignetteWave wave(true, true, false, true, target_drops_critical_loot);
			if (target_drops_critical_loot)
			{
				wave.loot = CriticalLootGoal(bring_back_loot, tractor_in_loot, destroy_loot);
			}

			// After the other wave: when it is down to one ship, or 8 s after a
			// wave of one.
			if (pre_battle_non_target_wave)
			{
				if (spawner.groups.back().ships.size() > 1)
				{
					wave.spawn_kind = SPAWN_SHIPS_LEFT;
					wave.spawn_value = 1;
				}
				else
				{
					wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
					wave.spawn_value = 8;
				}
			}
			else
			{
				wave.spawn_kind = SPAWN_WITH_PREVIOUS;
			}

			end_kind = 3;
			end_value = 99;
			PickShipChoice(wave.choice, difficulty * 1.5f, params.enemy_group);
			ok &= CreateVignetteWave(params, spawner, wave, position, false, name);
		}
	}

	spawner.end_kind = end_kind;
	spawner.end_value = end_value;
	return ok;
}

// The main battle at the mission's position: the defensive solars and the
// waves.
bool VignetteAssassinateStage::create_main_battle(const VignetteParams& params, BattleShipSpawner& spawner,
	float difficulty, MainBattleSolarSpawner& solars, const NpcRepInfo* name)
{
	bool ok = true;
	const Vector position = params.position;

	if (defensive_solars_at_main_battle)
	{
		ok = add_defensive_solars(params, solars);
	}

	const float half = difficulty * 0.5f;
	spawner.position = params.position;

	if (pk_all_ships)
	{
		VignetteWave wave(true, false, true, false, false);
		VignetteWave escort(false, false, false, false, false);
		escort.spawn_kind = SPAWN_AFTER_PREVIOUS;
		escort.spawn_value = 1;

		if (main_battle_wave_1)
		{
			PickShipChoice(wave.choice, difficulty, params.enemy_group);
			ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
		}

		if (friendly_ships_at_main_battle)
		{
			PickShipChoice(escort.choice, half, params.offer_group);
			ok &= CreateVignetteWave(params, spawner, EscortWave(escort), position, true, nullptr);
		}

		if (main_battle_wave_2)
		{
			if (main_battle_wave_1)
			{
				wave.spawn_kind = SPAWN_SHIPS_LEFT;
				wave.spawn_value = 1;
			}
			else
			{
				wave.spawn_kind = SPAWN_AFTER_START;
				wave.spawn_value = 8;
			}
			PickShipChoice(wave.choice, difficulty, params.enemy_group);
			ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
		}

		if (friendly_ships_after_30_s)
		{
			escort.spawn_kind = SPAWN_AFTER_START;
			escort.spawn_value = 60;
			PickShipChoice(escort.choice, half, params.offer_group);
			ok &= CreateVignetteWave(params, spawner, EscortWave(escort), position, true, nullptr);
		}

		if (continuous_reenforcements)
		{
			wave.required = false;
			wave.must_kill = true;
			wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
			wave.spawn_value = 240;
			PickShipChoice(wave.choice, difficulty, params.enemy_group);
			ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
			return ok;
		}

		if (friendly_ships_come_in_to_whoop_up)
		{
			// Three waves of friends, 9 s, 25 s and 25 s apart.
			escort.spawn_kind = SPAWN_AFTER_PREVIOUS;
			escort.spawn_value = 9;
			PickShipChoice(escort.choice, half, params.offer_group);
			ok &= CreateVignetteWave(params, spawner, EscortWave(escort), position, true, nullptr);
			escort.spawn_value = 25;
			ok &= CreateVignetteWave(params, spawner, EscortWave(escort), position, true, nullptr);
			ok &= CreateVignetteWave(params, spawner, EscortWave(escort), position, true, nullptr);
		}
		return ok;
	}

	if (main_battle_non_target_wave)
	{
		VignetteWave wave;
		wave.required = target_spawns_at_main_battle;
		wave.must_kill = target_spawns_at_main_battle;
		PickShipChoice(wave.choice, difficulty, params.enemy_group);
		ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
	}

	if (target_spawns_at_main_battle)
	{
		VignetteWave wave(true, true, false, true, false);
		if (main_battle_non_target_wave)
		{
			wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
			wave.spawn_value = 45;
		}
		else
		{
			wave.spawn_kind = SPAWN_WITH_PREVIOUS;
		}

		wave.critical_loot = target_drops_critical_loot;
		if (target_drops_critical_loot)
		{
			wave.loot = CriticalLootGoal(bring_back_loot, tractor_in_loot, destroy_loot);
		}

		// The target with its escort is harder, alone harder still.
		float target_difficulty = difficulty * 1.5f;
		if (!main_battle_non_target_wave)
		{
			target_difficulty = target_difficulty * 1.3f;
		}
		PickShipChoice(wave.choice, target_difficulty, params.enemy_group);
		ok &= CreateVignetteWave(params, spawner, wave, position, false, name);
	}

	if (wave_just_after_main_battle_starts)
	{
		VignetteWave wave;
		wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
		wave.spawn_value = 240;
		PickShipChoice(wave.choice, difficulty, params.enemy_group);
		ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
	}

	if (continuous_reenforcements)
	{
		VignetteWave wave;
		wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
		wave.spawn_value = 120;
		PickShipChoice(wave.choice, difficulty, params.enemy_group);
		ok &= CreateVignetteWave(params, spawner, wave, position, false, nullptr);
	}

	return ok;
}
