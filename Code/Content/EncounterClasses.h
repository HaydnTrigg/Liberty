#pragma once

#ifndef ENCOUNTERCLASSES_H
#define ENCOUNTERCLASSES_H

#include <stdio.h>

#include <list>
#include <map>
#include <vector>

#include <Common/FmtStr.h>
#include <Common/ID_String.h>
#include <Common/SMEventData.h>
#include <Common/StateMachineGroup.h>
#include <Common/StateMachineMessage.h>
#include <Common/StateMachineMessageHandler.h>
#include <Common/TString.h>
#include <x86math/3dMath.h>

#include "MissionClasses.h"

/*
 * EncounterClasses.h
 *
 * The encounters of the random missions, as far as several objects share
 * them:
 *
 *	- the triggers (StateMachineHelpers.cpp): state machines that send their
 *	  receiver a TriggerMessage when a player comes near a place, leaves it or
 *	  a time runs out, and TriggerGroup, a state machine group that keeps them;
 *	- the encounter messages and the running encounter, EncounterGroup
 *	  (EncounterStateMachine.cpp), which a DestroyMission starts one after the
 *	  other;
 *	- the description an encounter is built from, EncounterDesc, with its mission
 *	  texts (EncounterText);
 *	- the vignette generator (Vignette.cpp), which makes the descriptions of a
 *	  mission the mission board asks for (VignetteParams, VignetteTreePath);
 *	- the bonus loot (BonusLoot.cpp) and the solar formations
 *	  (SolarFormations.cpp) the vignettes place.
 *
 * What only EncounterStateMachine.cpp / Vignette.cpp use (the objectives, the
 * spawners, the decision tree's nodes ...) is theirs.
 */

class BattleEncounterDesc;
class EncounterCommLine;
class EncounterLootMachine;
class EncounterObject;
class EncounterObjectList;
class EncounterObjective;
class EncounterRuleTable;
class EncounterShipMachine;
class EncounterSolarMachine;
class INI_Reader;
class RandomMission;
struct EncounterObjectPart;
struct EncounterShipGroup;
struct EncounterSolarGroup;

// ---- Triggers -------------------------------------------------------------

// The message type of TriggerMessage.
extern const unsigned int SMM_TRIGGER;

// What a trigger sends its receiver when it fires.
class TriggerMessage : public StateMachineMessage
{
public:
	TriggerMessage(unsigned int trigger, bool last, unsigned int object)
		: StateMachineMessage(SMM_TRIGGER), trigger(trigger), last(last), object(object)
	{
	}

	StateMachineMessage* clone() const override;

	unsigned int trigger;				// the trigger's id
	bool last;							// it fires only once: no more messages
	unsigned int object;				// what made it fire (a ship)
};

// The base of the triggers. A trigger starts in state 0 and arms itself (1,
// on_start), waits there for its condition (on_wait, the derived classes),
// fires in 2 (on_fire: the message to the receiver), then ends in 4 (once) or
// waits out its delay in 3 and arms itself again.
class StateTrigger : public StateMachineMessageHandler
{
public:
	StateTrigger(unsigned int id, unsigned int receiver, bool once, float delay);

	// By state: on_start, on_wait, on_fire, on_delay, on_done.
	bool handle_event(const SMEventData* event, const int& state) override;

	virtual void set_object(unsigned int object);
	virtual bool on_start(const SMEventData* event, const int& state);
	virtual bool on_wait(const SMEventData* event, const int& state) = 0;
	virtual bool on_fire(const SMEventData* event, const int& state);
	virtual bool on_delay(const SMEventData* event, const int& state);
	virtual bool on_done(const SMEventData* event, const int& state);
	virtual void fire();

	unsigned int receiver;				// the handler the message goes to
	unsigned int object;				// TriggerMessage::object
	bool once;
	float delay;						// state 3: the time before it arms itself again (0: at once)
	double fire_time;					// the game time it fired at
	unsigned int id;					// TriggerMessage::trigger
};

// Fires when a player's ship comes within 'radius' of a point of a system.
class PlayerNearTrigger : public StateTrigger
{
public:
	PlayerNearTrigger(unsigned int id, unsigned int receiver, unsigned int system, const Vector& position, float radius,
		const std::vector<MPlayer*>* players);

	bool on_wait(const SMEventData* event, const int& state) override;

	Vector position;
	float radius_sq;
	unsigned int system;
	const std::vector<MPlayer*>* players;
};

// Fires 'time' seconds after it is armed.
class TimerTrigger : public StateTrigger
{
public:
	TimerTrigger(unsigned int id, unsigned int receiver, float time);

	bool on_wait(const SMEventData* event, const int& state) override;

	float time;
};

// Fires when no player's ship of the system is within 'radius' of a point any
// more (the object is the last ship that was).
class PlayerFarTrigger : public StateTrigger
{
public:
	PlayerFarTrigger(unsigned int id, unsigned int receiver, unsigned int system, const Vector& position, float radius,
		const std::vector<MPlayer*>* players);

	bool on_wait(const SMEventData* event, const int& state) override;

	Vector position;
	float radius_sq;
	unsigned int system;
	const std::vector<MPlayer*>* players;
};

// A state machine group that keeps the ids of its triggers: those added with
// add_state_trigger are removed with every state change.
class TriggerGroup : public StateMachineGroup
{
public:
	TriggerGroup(IMessageRouter* router);
	virtual ~TriggerGroup();

	void remove_trigger(unsigned int id);
	void add_state_trigger(StateMachineMessageHandler* machine);
	void add_trigger(StateMachineMessageHandler* machine);

protected:
	void handle_state_change() override;

	// Removes the machines of a list of ids from the group and empties the
	// list.
	void remove_all(std::vector<unsigned int>& ids)
	{
		std::vector<unsigned int>::iterator it = ids.begin();
		while (it != ids.end())
		{
			remove_state_machine(*it);
			it = ids.erase(it);
		}
	}

	std::vector<unsigned int> triggers;
	std::vector<unsigned int> state_triggers;
};

// ---- Encounter messages ---------------------------------------------------

// The messages between a DestroyMission and its encounters
// (EncounterStateMachine.cpp's message types).
extern const unsigned int MSG_ENCOUNTER_START;		// the mission starts the encounter
extern const unsigned int MSG_ENCOUNTER_STARTED;	// the encounter has started
extern const unsigned int MSG_ENCOUNTER_DONE;		// the encounter has ended
extern const unsigned int MSG_ENCOUNTER_TIMER;		// the encounter failed (EncounterTimerMessage)
extern const unsigned int MSG_UNKNOWN_1128;			// sets DestroyMission::unknown25C (nothing sends it)

// An encounter failed: the reason.
class EncounterTimerMessage : public StateMachineMessage
{
public:
	EncounterTimerMessage(unsigned int value);

	StateMachineMessage* clone() const override;

	unsigned int value;
};

// A controller event handed on to the encounters (DestroyMission: CONTROLLER_MSG_GROUP_MEMBER_REMOVED).
class EncounterEventMessage : public StateMachineMessage
{
public:
	EncounterEventMessage(unsigned int value);

	StateMachineMessage* clone() const override;

	unsigned int value;
};

// ---- Mission texts --------------------------------------------------------

// What fills the parameters of a mission text: 'param' is a g_text_params
// value; false if it is not known.
struct IEncounterTextParams
{
	virtual bool append_param(int param, FmtStr* text) = 0;
};

// A mission text with mad lib parameters.
class EncounterText
{
public:
	EncounterText() : strid(0)
	{
	}

	virtual ~EncounterText()
	{
	}

	// The string id, then the parameters (g_text_params names) from value
	// 'first' of the current line.
	virtual void read(INI_Reader& ini, unsigned int first);

	// The text with its parameters, each appended by 'params'.
	virtual const FmtStr* get_text(IEncounterTextParams* params);

	// No string id.
	virtual bool is_empty() const;

	FmtStr text;
	unsigned int strid;
	std::vector<int> params;			// g_text_params values
};

// The names of the vignette files' enumerations (FindNamedValue): the comm
// events (IN_SPACE_IN_SYSTEM, LEFT_COMBAT_AREA ...), the comm receivers (BASE,
// BIG_SOLAR, BIG_SHIP ... PLAYERS_OUT_OF_SYSTEM) and the text parameters
// (FSTRING_PARAM_NONE, offer_group ... target_system). The first name of each
// is "NONE".
extern NamedValue g_comm_events[17];
extern NamedValue g_comm_receivers[12];
extern NamedValue g_text_params[15];

// ---- Encounter descriptions -----------------------------------------------

// What an encounter is built from: the vignette generator makes one per
// encounter of a random mission (kind 1 - 3: a battle, BattleEncounterDesc).
class EncounterDesc : public IEncounterTextParams, public RefCounted
{
public:
	EncounterDesc(int kind);
	virtual ~EncounterDesc();

	bool append_param(int param, FmtStr* text) override;

	RandomMission* mission;				// the mission it belongs to (set when it starts)
	int kind;
	SystemInfo* system;
	int mc_costume;						// the offering faction's "mc_costume"
	unsigned int voice;					// "mc_leg_m01"
	unsigned int offer_base;
	unsigned int offer_group;			// reputation groups (-1: none)
	unsigned int enemy_group;
	float level;						// the level of the difficulty
	int reward;
	float rep_hit;
	float rep_reward;
	FmtStr title;						// the offer text
	unsigned char mission_type;			// 0 assassinate a solar, 1 destroy solars, 2 assassinate a ship,
										// 3 destroy the loot, 4 bring it back, 5 tractor it in
	EncounterText reward_text;
	EncounterText failure_text;
};

// A counted reference to a description, taken when the encounter is built.
// (As shipped: the description must not be null.)
struct EncounterDescRef
{
	EncounterDescRef(EncounterDesc* desc) : desc(desc)
	{
		desc->AddRef();
	}

	~EncounterDescRef()
	{
		if (desc != nullptr)
		{
			desc->Release();
			desc = nullptr;
		}
	}

	// The description as a battle's (EncounterStateMachine.cpp defines it).
	BattleEncounterDesc* operator->() const;

	EncounterDesc* desc;
};

// ---- The running encounter ------------------------------------------------

// The state machine group of an encounter: its objectives, the objects it
// spawns (the solar, ship and loot machines) and their rules.
class EncounterGroup : public TriggerGroup, public IEncounterTextParams
{
public:
	EncounterGroup(EncounterDesc* desc);

	virtual ~EncounterGroup()
	{
	}

	bool handle_event(const SMEventData* event, const int& state) override;
	virtual void clean_up();	// the encounter is over: what it leaves in space is released

	// The system of the encounter (an objective's, else the description's).
	virtual unsigned int get_system();
	virtual EncounterObject* find_solar(TString<48> name);
	virtual EncounterObject* find_ship(TString<48> name);

	// The default test of a rule.
	virtual bool test_rule(bool done, EncounterCommLine* rule, MPlayer* player);

	// The state is not 5, 6 or 7.
	virtual bool is_running();

	virtual bool on_start(const SMEventData* event, const int& state);
	virtual bool on_wait(const SMEventData* event, const int& state);
	virtual bool on_ready(const SMEventData* event, const int& state);

	// After the objective list changed.
	virtual void update_objectives();

	// Every player gets the single temporary objective.
	virtual void send_temporary_objectives();

	// The objectives of a player of the encounter's system: the encounter's
	// tasks, then the nav path (update_path).
	virtual void update_player(unsigned int client);
	virtual bool update_path(MissionPlayer* player, bool& changed);

	virtual void on_player_ship(unsigned int ship);		// CONTROLLER_MSG_GROUP_MEMBER_ADDED
	virtual void on_player(MPlayer* player);			// CONTROLLER_MSG_CHARACTER_LOADED

	// The solars of a spawner (each through spawn_solar), a solar, a group of
	// ships ('main': the main battle's), the loot of a part, the loot of a
	// destroyed ship's parts.
	virtual void spawn_solars(std::list<EncounterSolarGroup>* groups);
	virtual bool spawn_solar(EncounterSolarGroup* group);
	virtual bool spawn_ships(EncounterShipGroup* group, bool main);
	virtual bool spawn_loot(EncounterObjectPart* part);
	virtual void on_ship_destroyed(EncounterObject* ship);
	virtual void on_timeout() = 0;

	std::vector<MPlayer*>& get_players();
	std::map<unsigned int, MPlayer*>& get_player_map();
	void add_objective(int type, EncounterObjective* objective);
	void insert_objective(int type, EncounterObjective* objective, std::vector<EncounterObjective*>::iterator where);
	bool restart_objective(int type);
	bool remove_objective(int type);
	// objectives.end() if there is none.
	std::vector<EncounterObjective*>::iterator find_objective(int type);
	bool has_ship_objectives();
	bool has_loot_objectives();
	void start_main_battle();
	void start_solars();

	// The objectives of a group of ships just spawned (the spawner's rules).
	void add_ship_objectives(EncounterObjectList& ships, EncounterRuleTable& table);
	void on_ship_group_destroyed(unsigned int ship);

	EncounterSolarMachine* solars;
	EncounterShipMachine* ships;
	EncounterLootMachine* loot;
	ObjectiveList tasks;				// the mission objectives the encounter's objectives made
	bool objectives_changed;
	std::vector<EncounterObjective*> objectives;
	RandomMission* mission;
	EncounterDescRef description;
	Vector position;					// the encounter's centre
	float radius;
	bool defensive_spawned;				// the first defensive ship / big ship / friendly ship spawned:
	bool big_ship_spawned;				// the comm events are sent once
	bool friendly_spawned;
	bool engaged;						// the players came within the alert range (single player: docking fails)
	int result;							// why the encounter ends (state 6 sends it)
};

// The running encounter of a description of kind 1 - 3 (false: another kind).
bool CreateEncounter(EncounterDesc* desc, EncounterGroup*& group);

// ---- The vignette generator -----------------------------------------------

// What the generator builds a mission's encounters from.
struct VignetteParams
{
	VignetteParams();

	unsigned int offer_group;
	unsigned int enemy_group;
	int reward;
	float rep_reward;
	float rep_hit;
	unsigned int offer_base;
	float difficulty;
	unsigned int zone;
	Vector position;
	unsigned int player;
	unsigned int system;
};

// The path from the root of the decision tree to a node, one flag per level
// ("tree_path = TFTF"): a random mission saves it.
class VignetteTreePath final : public std::vector<bool>
{
public:
	virtual void save(FILE* file);
	virtual void read_value(INI_Reader& ini);
};

class VignetteGenerator;

// The one generator (Vignette.cpp's decision tree); null while there is none.
extern VignetteGenerator* g_vignette_generator;

// The vignette generator: RandomMissions\VignetteParams.ini's decision tree.
class VignetteGenerator
{
public:
	VignetteGenerator()
	{
		g_vignette_generator = this;
	}

	virtual ~VignetteGenerator()
	{
		g_vignette_generator = nullptr;
	}

	virtual void load(INI_Reader& ini) = 0;
	virtual void reset() = 0;

	// The encounter of a mission request and the path it took (false: none).
	virtual bool create(const VignetteParams& params, RefPtr<EncounterDesc>& desc, VignetteTreePath& path) = 0;

	// The reward of a difficulty (Diff2Money.ini) and the difficulties of the
	// NPC ranks (NpcRankToDiff.ini).
	static std::map<float, int> money;
	static std::map<int, std::vector<float>> rank_difficulty;
};

// The reward of a mission of a difficulty.
int GetMissionReward(float difficulty);

// ---- Bonus loot -----------------------------------------------------------

// An [RMBonusLoot] block (its weight is kept beside it).
struct BonusLoot
{
	BonusLoot() : archetype(0), min_count(0), max_count(0), min_difficulty(0.0f), max_difficulty(0.0f)
	{
	}

	unsigned int archetype;				// "archetype" (pub::GetEquipmentID)
	int min_count;						// "num_to_drop" (min [, max])
	int max_count;
	float min_difficulty;				// "difficulty_range"
	float max_difficulty;
};

// A bonus loot of a reputation group for a difficulty, picked by weight (0:
// none).
const BonusLoot* PickBonusLoot(unsigned int group, float difficulty);

// The chance that a vignette drops bonus loot ([Global] BonusLootDropChance,
// 0 .. 1).
float GetBonusLootChance();

void ReadBonusLoot(INI_Reader& ini);

// ---- Solar formations -----------------------------------------------------

// A "pos" line of a [SolarFormation].
struct SolarFormationEntry
{
	SolarFormationEntry(bool required, const Transform& xform, unsigned int kind)
		: required(required), xform(xform), kind(kind)
	{
	}

	bool required;						// mandatory / optional
	Transform xform;					// x, y, z [, the rotation as a quaternion w, x, y, z]
	unsigned int kind;					// g_solar_kinds
};

// A [SolarFormation] block of RandomMissions\SolarFormations.ini.
class SolarFormation
{
public:
	SolarFormation() : type(-1)
	{
	}

	int get_count() const;

	// 0 for a bad index.
	const SolarFormationEntry* get_entry(unsigned int index) const;

	// The kinds of the required / the optional entries, added to 'kinds'.
	void get_required_kinds(VectorSet<unsigned int>& kinds) const;
	void get_optional_kinds(VectorSet<unsigned int>& kinds) const;

	ID_String nickname;
	int type;							// big_solar_formation 0, battle_background 1, defensive_outpost 2,
										// loot_group 3 (-1: none)
	std::vector<SolarFormationEntry> entries;
};

typedef std::map<unsigned int, SolarFormation> SolarFormationMap;

// The solar formations by nickname id.
SolarFormationMap& GetSolarFormations();

void ReadSolarFormations(INI_Reader& ini);

#endif // ENCOUNTERCLASSES_H
