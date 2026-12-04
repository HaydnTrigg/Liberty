#pragma once

#ifndef CONTENT_VIGNETTE_H
#define CONTENT_VIGNETTE_H

#include <list>
#include <map>
#include <utility>
#include <vector>

#include <Common/FmtStr.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <x86math/3dMath.h>

#include "EncounterStateMachine/EncounterStateMachine.h"

/*
 * Vignette.h
 *
 * The vignette generator: the random missions' battles built from
 * RandomMissions\VignetteParams.ini, a decision tree of [DecisionNode],
 * [DataNode] and [DocumentationNode] sections. For a mission request the
 * generator picks a leaf whose groups and difficulty fit, a path from the
 * root down to it, and walks that path: each node it passes decides
 * something about the battle (the kind of mission, the solars, the waves of
 * ships) through the current stage (VignetteStage), and the nodes' data
 * give the offer text, the objective texts, the reward / failure texts and
 * the comm sequences. The last stage builds the BattleEncounterDesc
 * (EncounterStateMachine.h) the random mission runs.
 *
 * The generator also keeps the tables of NpcRankToDiff.ini (the difficulty of
 * a formation of NPCs of a rank by its size) and Diff2Money.ini (the reward
 * of a difficulty), and reads the other RandomMissions files the vignettes
 * use (bonus loot, solar formations, killable solars, critical loot).
 */

// ---- Node data ----------------------------------------------------------

// One text of an "offer_text": a string id with its parameters (g_text_params
// values); 'number' selects it by the number of the groups it names (1
// singular, 2 plural, 3 either).
struct VignetteOfferLine
{
	VignetteOfferLine() : strid(0), number(3)
	{
	}

	bool has_param(int param) const
	{
		for (int value : params)
		{
			if (value == param)
			{
				return true;
			}
		}
		return false;
	}

	unsigned int strid;
	int number;
	std::vector<int> params;
};

// "offer_text = append|replace, strid, param ..., singular|plural, strid ...":
// texts that are appended to the offer of the nodes above, or replace it.
class VignetteOfferText
{
public:
	VignetteOfferText() : append_mode(false)
	{
	}

	void read(INI_Reader& ini);
	bool is_empty() const;

	// Appends the texts that fit the number of the offering and the hostile
	// group, their parameters filled in by 'params'.
	void append(bool offer_singular, bool hostile_singular, FmtStr& text, IEncounterTextParams& params) const;

	bool append_mode;					// "append"; "replace": false
	std::vector<VignetteOfferLine> lines;
};

// "comm_sequence = event, audience, a, min delay, max delay, speaker, line,
// speaker, line ...": the comm lines an encounter event starts.
struct VignetteCommLine
{
	VignetteCommLine() : event(0), receiver(COMM_BASE), unknown08(0.0f), min_delay(0.0f), max_delay(0.0f)
	{
	}

	void read(INI_Reader& ini);

	int event;							// EncounterCommEvent (g_comm_events)
	int receiver;						// the audience (g_comm_receivers)
	float unknown08;					// read, not used
	float min_delay;					// at most 5 s for the global success / failure events
	float max_delay;
	std::vector<SceneString> lines;		// the speaker (g_comm_receivers) and the voice line
};

// A difficulty interval ("difficulty = min, max").
class VignetteRange
{
public:
	VignetteRange() : low(0.0f), high(0.0f)
	{
	}

	VignetteRange(float low, float high) : low(low), high(high)
	{
	}

	bool contains(float value) const
	{
		return low <= value && value <= high;
	}

	bool overlaps(const VignetteRange& other) const;
	void read(INI_Reader& ini);

	bool operator==(const VignetteRange& other) const
	{
		return other.low == low && other.high == high;
	}

	VignetteRange& operator+=(const VignetteRange& other)
	{
		low += other.low;
		high += other.high;
		return *this;
	}

	float low;
	float high;
};

// The difficulty intervals of the leaves below a node.
class VignetteRangeList
{
public:
	// Adds a range that is not in the list yet.
	void add(const VignetteRange& range);

	void add(const VignetteRangeList& other)
	{
		for (const VignetteRange& range : other.ranges)
		{
			add(range);
		}
	}

	// Moves every range by 'range'; an empty list gets 'range'.
	void shift(const VignetteRange& range);

	bool contains(float value) const
	{
		for (const VignetteRange& range : ranges)
		{
			if (range.contains(value))
			{
				return true;
			}
		}
		return false;
	}

	bool overlaps(const VignetteRange& other) const
	{
		for (const VignetteRange& range : ranges)
		{
			if (range.overlaps(other))
			{
				return true;
			}
		}
		return false;
	}

	std::list<VignetteRange> ranges;
};

// The objective texts of a node by EncounterObjectiveType ("objective_text =
// name, strid, param ...").
class VignetteObjectiveTexts : public std::map<int, EncounterText>
{
public:
	void read(INI_Reader& ini, unsigned int first);
};

// The data of a node ([DataNode]).
class VignetteNodeData
{
public:
	VignetteNodeData() : weight(0.0f), zone_types(7)
	{
	}

	// False for a key that is not the data's.
	bool read_value(INI_Reader& ini);

	float weight;						// of a leaf (0 is read as 1)
	std::vector<VignetteOfferText> offer_texts;
	VignetteObjectiveTexts objective_texts;
	EncounterText failure_text;
	EncounterText reward_text;
	VignetteRange difficulty;			// the node's share of the difficulty
	VectorSet<unsigned int> offer_groups;	// "offer_group": reputation groups ("all")
	VectorSet<unsigned int> hostile_groups;	// "hostile_group"
	std::vector<VignetteCommLine> comm_sequence;
	unsigned int zone_types;			// "allowable_zone_types": 1 open, 2 field, 4 exclusion (SystemZone::type)
};

// A node of the decision tree.
class VignetteNode
{
public:
	VignetteNode() : id(static_cast<unsigned int>(-1)), implemented(true), first_chance(-1.0f)
	{
	}

	void read(INI_Reader& ini);

	// False for a key that is not the node's own.
	bool read_value(INI_Reader& ini);

	// The chance that a path takes the first child.
	float get_first_chance() const
	{
		if (first_chance == -1.0f)
		{
			return 1.0f / children.size();
		}
		return first_chance;
	}

	// The node's groups and a difficulty range of the leaves below it hold
	// the request's.
	bool fits(const VignetteParams& params) const
	{
		return data.offer_groups.contains(params.offer_group) && data.hostile_groups.contains(params.enemy_group) &&
			ranges.contains(params.difficulty);
	}

	ID_String nickname;					// "nickname": the decision the node stands for
	unsigned int id;					// "node_id"
	std::vector<unsigned int> parents;
	std::vector<unsigned int> children;	// "child_node": the first and the second branch
	bool implemented;					// "implemented": false switches the nodes below off
	VignetteRangeList ranges;			// the difficulties of the leaves below
	VignetteNodeData data;
	float first_chance;					// -1: all children alike (nothing sets it)
};

// ---- Stages ---------------------------------------------------------------

// The NPC fighters of a wave: their rank and number for a difficulty.
struct VignetteShipChoice
{
	VignetteShipChoice() : difficulty(0.0f), rank(0), count(0)
	{
	}

	VignetteShipChoice(float difficulty, int rank, int count) : difficulty(difficulty), rank(rank), count(count)
	{
	}

	float difficulty;
	int rank;
	int count;							// 0: none
};

// A wave of ships of a vignette: what CreateVignetteWave makes a group of
// (the names are EncounterShipGroup's).
struct VignetteWave
{
	VignetteWave() : required(false), target(false), must_kill(false), ends_ship_objectives(false),
		critical_loot(false), loot(0), spawn_kind(SPAWN_WITH_PREVIOUS), spawn_value(-1)
	{
	}

	VignetteWave(bool required, bool target, bool must_kill, bool ends_ship_objectives, bool critical_loot)
		: required(required), target(target), must_kill(must_kill), ends_ship_objectives(ends_ship_objectives),
		critical_loot(critical_loot), loot(0), spawn_kind(SPAWN_WITH_PREVIOUS), spawn_value(-1)
	{
	}

	bool required;						// the battle waits for it
	bool target;						// its first ship is the assassination target (the others are escorts)
	bool must_kill;						// its ships are objectives
	bool ends_ship_objectives;
	bool critical_loot;					// its first ship carries the critical loot
	VignetteShipChoice choice;
	int loot;							// the critical loot's goal (LOOT_GOAL_*)
	int spawn_kind;						// SPAWN_*
	int spawn_value;
};

// A stage of the generator. The path's nodes are handed to the current
// stage (select); when it has made its decision (decided) the next stage
// takes over (next), and the last one creates the description (create).
// The first stage decides the kind of the mission.
class VignetteStage
{
public:
	VignetteStage() : random_mission(false), destroy_solars(false), assassinate(false), destroy_ships(false),
		loot_item(false)
	{
	}

	virtual ~VignetteStage()
	{
	}

	virtual bool decided();

	// 'branch': the path takes the node's first child. True if the node's
	// decision was taken.
	virtual bool select(const VignetteNode& node, bool branch);
	virtual VignetteStage* next();
	virtual bool create(const VignetteParams& params, RefPtr<EncounterDesc>& desc);

	// Whether the mission has an objective of a type.
	virtual bool has_objective(int type);

	bool random_mission;
	bool destroy_solars;
	bool assassinate;
	bool destroy_ships;
	bool loot_item;
};

// The stage of the missions that decide nothing more and create nothing
// ("destroy_ships_mission", "loot_item_mission", and after "cavalry").
class VignetteFinalStage : public VignetteStage
{
public:
	bool decided() override
	{
		return false;
	}

	bool select(const VignetteNode& node, bool branch) override
	{
		return false;
	}
};

// "destroy_solars_mission": the solars of the battle and its ships.
class VignetteDestroySolarsStage : public VignetteStage
{
public:
	VignetteDestroySolarsStage()
	{
		clear();
	}

	VignetteDestroySolarsStage(const VignetteStage& stage) : VignetteStage(stage)
	{
		clear();
	}

	void clear();

	bool decided() override
	{
		return cavalry;
	}

	bool select(const VignetteNode& node, bool branch) override;
	VignetteStage* next() override;
	bool create(const VignetteParams& params, RefPtr<EncounterDesc>& desc) override;
	bool has_objective(int type) override;

	// The solars: a solar formation with the kinds of the mission, a killable
	// solar of the enemy for each kind.
	bool create_solars(const VignetteParams& params, MainBattleSolarSpawner& spawner);

	bool big_solar;
	bool pk_big_solar;
	bool defensive_solars;
	bool pk_defensive_solars;
	bool cavalry;
	bool hostile_ships;
	bool pk_hostile_ships;
	bool hostile_ships_at_installation;
	bool hostile_ships_after_30_s;
	bool hostile_waves;
	bool friendly_ships;
	bool friendly_ships_at_installation;
	bool friendly_ships_after_30_s;
	bool friendly_waves;
};

// The stage after a "cavalry" node. As shipped: it is made anew, not from
// the stage before it, so it creates the battle without any of the
// decisions taken so far.
class VignetteCavalryStage : public VignetteDestroySolarsStage
{
public:
	bool decided() override
	{
		return false;
	}

	bool select(const VignetteNode& node, bool branch) override
	{
		return false;
	}
};

// "assassinate_mission": the target (a named NPC ship of the enemy, or a
// solar), the pre battle and the main battle.
class VignetteAssassinateStage : public VignetteStage
{
public:
	VignetteAssassinateStage(const VignetteStage& stage) : VignetteStage(stage)
	{
		clear();
	}

	void clear();

	bool decided() override
	{
		return false;
	}

	bool select(const VignetteNode& node, bool branch) override;

	VignetteStage* next() override
	{
		return nullptr;
	}

	bool create(const VignetteParams& params, RefPtr<EncounterDesc>& desc) override;
	bool has_objective(int type) override;

	// One to three defensive solars of the enemy at the main battle.
	bool add_defensive_solars(const VignetteParams& params, MainBattleSolarSpawner& spawner);

	// The waves of the pre battle / the main battle ('name': the target's).
	bool create_pre_battle(const VignetteParams& params, PreBattleSpawner& spawner, float difficulty,
		const NpcRepInfo* name);
	bool create_main_battle(const VignetteParams& params, BattleShipSpawner& spawner, float difficulty,
		MainBattleSolarSpawner& solars, const NpcRepInfo* name);

	bool assassinate_ship;
	bool assassinate_solar;
	bool target_drops_critical_loot;
	bool bring_back_loot;
	bool tractor_in_loot;
	bool destroy_loot;
	bool target_spawns_with_wave;
	bool pre_battle;
	bool target_spawns_at_pre_battle;
	bool pre_battle_non_target_wave;
	bool pre_battle_wave_runs;
	bool pk_pre_battle_wave;
	bool target_runs_to_main_battle;
	bool main_battle;
	bool defensive_solars_at_main_battle;
	bool target_spawns_at_main_battle;
	bool main_battle_non_target_wave;
	bool wave_just_after_main_battle_starts;
	bool continuous_reenforcements;
	bool pk_all_ships;
	bool pre_battle_wave_1;
	bool pre_battle_wave_2;
	bool main_battle_wave_1;
	bool main_battle_wave_2;
	bool friendly_ships_at_main_battle;
	bool friendly_ships_after_30_s;
	bool friendly_ships_come_in_to_whoop_up;
};

// ---- The tree -------------------------------------------------------------

// The decision tree of RandomMissions\VignetteParams.ini: the one generator
// (a static object of VignetteTree.cpp; its constructor reads the
// RandomMissions files).
class VignetteDecisionTree : public VignetteGenerator
{
public:
	VignetteDecisionTree();
	~VignetteDecisionTree();

	void load(INI_Reader& ini) override;
	void reset() override;
	bool create(const VignetteParams& params, RefPtr<EncounterDesc>& desc, VignetteTreePath& path) override;

private:
	// A leaf for a request, picked by the leaves' weights (-1: none).
	unsigned int pick_leaf(const VignetteParams& params);

	// The paths from the root to the node 'id' whose nodes' ranges hold
	// 'range' and that the offering group may take; 'path' holds the steps
	// below the node.
	void find_paths(std::vector<VignetteTreePath>& paths, std::list<bool>& path, unsigned int id, VignetteRange range,
		unsigned int group);

	// One of the paths, picked by the chances of its branches (null: none).
	VignetteTreePath* pick_path(std::vector<VignetteTreePath>& paths);

	bool find_path(VignetteTreePath& path, unsigned int leaf, float difficulty, unsigned int group);

	// Switches the nodes below an unimplemented one off.
	void disable(const std::vector<unsigned int>& children);

	// The difficulty ranges of the nodes below 'id': each child's own range
	// added to its parent's.
	void add_ranges(unsigned int id);

	// Links the nodes (parents), finds the root and the leaves, switches off
	// what is not implemented and computes the ranges.
	void build();

	// The objectives of the battle's spawners, one per objective text.
	void add_rules(const VignetteParams& params, RefPtr<EncounterDesc>& desc, VignetteObjectiveTexts& objectives);

	// The texts of the path's nodes: the objective texts, the offer, the
	// reward and failure texts.
	void add_texts(const VignetteParams& params, VignetteTreePath& path, RefPtr<EncounterDesc>& desc);

	// The comm sequences of the path's nodes.
	void add_comms(VignetteTreePath& path, BattleEncounterDesc* battle);

	// The encounter a path describes.
	bool make_encounter(VignetteTreePath& path, const VignetteParams& params, RefPtr<EncounterDesc>& desc);

	bool loaded;
	bool built;
	unsigned int root;
	std::vector<unsigned int> leaves;
	std::map<unsigned int, VignetteNode> nodes;
};

// ---- Functions --------------------------------------------------------------

// RandomMissions\NpcRankToDiff.ini into VignetteGenerator::rank_difficulty.
void LoadRankDifficulties(INI_Reader& ini);

// The rank and the number of a faction's fighters for a difficulty (count 0:
// none).
void PickShipChoice(VignetteShipChoice& choice, float difficulty, unsigned int faction);

// A random solar formation whose required kinds are all in 'kinds' and whose
// kinds cover all of 'kinds'; null if none fits.
const SolarFormation* PickSolarFormation(const VectorSet<unsigned int>& kinds);

// A wave of ships (hostile or friendly) at a position: a new group of the
// spawner. 'name' is the target's for its first ship.
bool CreateVignetteWave(const VignetteParams& params, BattleShipSpawner& spawner, const VignetteWave& wave,
	const Vector& position, bool friendly, const NpcRepInfo* name);

#endif // CONTENT_VIGNETTE_H
