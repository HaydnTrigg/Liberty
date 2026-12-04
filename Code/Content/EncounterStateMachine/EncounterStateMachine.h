#pragma once

#ifndef CONTENT_ENCOUNTERSTATEMACHINE_H
#define CONTENT_ENCOUNTERSTATEMACHINE_H

#include <list>
#include <map>
#include <vector>

#include <Common/FmtStr.h>
#include <Common/MessageHandler.h>
#include <Common/SMControllerEvent.h>
#include <Common/SMEventData.h>
#include <Common/SMMessage.h>
#include <Common/StateMachineMessage.h>
#include <Common/StateMachineMessageHandler.h>
#include <Common/TString.h>
#include <x86math/3dMath.h>

#include "EncounterClasses.h"
#include "GcsClasses.h"

/*
 * EncounterStateMachine.h
 *
 * The battle encounters of the random missions, as EncounterStateMachine's
 * units and the vignette generator (Vignette\) share them.
 *
 * A battle's description (BattleEncounterDesc) is what the vignette
 * generator builds: its spawners - the pre battle's ships, the main battle's
 * solars and ships - with the groups they spawn (EncounterShipGroup,
 * EncounterSolarGroup) and the loot their objects carry
 * (EncounterObjectPart), the objectives of each spawner by type
 * (EncounterRuleTable) and the comm conditions of the encounter's events
 * (EncounterCondition with its EncounterCommLines).
 *
 * The running encounter (EncounterGroup, BattleEncounter) keeps three state
 * machines, one per kind of object it spawned (its solars, ships and loot):
 * each keeps the records of its objects (EncounterObject) and turns the
 * server's events about them into messages to the encounter.
 */

class BattleEncounter;
class EncounterGroup;
struct NpcRepInfo;
struct VignetteCriticalLoot;

// ---- Constants ------------------------------------------------------------

// The objectives of an encounter (the keys of its rule tables; the vignette
// files' "objective_text" names). The vignettes name the ship objectives 6 -
// 8 per battle (19 - 21 the pre battle's, 22 - 24 the main battle's).
enum EncounterObjectiveType
{
	OBJECTIVE_GUIDE_TO_PRE_BATTLE = 1,
	OBJECTIVE_GUIDE_TO_MAIN_BATTLE = 2,
	OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE = 3,
	OBJECTIVE_KILL_BIG_SOLAR = 4,
	OBJECTIVE_KILL_OTHER_SOLARS = 5,
	OBJECTIVE_KILL_SHIPS = 6,
	OBJECTIVE_KILL_BIG_SHIPS = 7,
	OBJECTIVE_DONT_KILL_SHIPS = 8,
	OBJECTIVE_RETURN_TO_BATTLE = 9,
	OBJECTIVE_DESTROY_LOOT = 10,
	OBJECTIVE_TRACTOR_LOOT = 11,
	OBJECTIVE_RETURN_LOOT = 12,
	OBJECTIVE_JETTISON_LOOT = 13,
	OBJECTIVE_PB_KILL_SHIPS = 19,
	OBJECTIVE_PB_KILL_BIG_SHIPS = 20,
	OBJECTIVE_PB_DONT_KILL_SHIPS = 21,
	OBJECTIVE_MB_KILL_SHIPS = 22,
	OBJECTIVE_MB_KILL_BIG_SHIPS = 23,
	OBJECTIVE_MB_DONT_KILL_SHIPS = 24,
};

// The events of an encounter that start comm conditions (g_comm_events).
enum EncounterCommEvent
{
	COMM_IN_SPACE_IN_SYSTEM = 1,
	COMM_IN_SPACE_NOT_IN_SYSTEM = 2,
	COMM_PLAYER_IN_PRE_BATTLE_SPAWN_RANGE = 3,
	COMM_SUCCESS_KILLED_ALL_GOING_TO_MAIN = 4,
	COMM_SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN = 5,
	COMM_PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE = 6,
	COMM_PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE = 7,
	COMM_FIRST_FRIENDLY_SPAWN = 8,
	COMM_FIRST_DEFENSIVE_SHIP_SPAWN = 9,
	COMM_FIRST_BIG_SHIP_SPAWN = 10,
	COMM_LEFT_COMBAT_AREA = 11,
	COMM_REENTERED_COMBAT_AREA = 12,
	COMM_GLOBAL_SUCCESS = 13,
	COMM_GLOBAL_FAIL_COMBAT_RANGE = 14,
	COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT = 15,
	COMM_GLOBAL_FAIL_OTHER = 16,
};

// Who says a comm line and who hears it (g_comm_receivers): the speakers 1 -
// 5, the audiences 6 - 11.
enum EncounterCommReceiver
{
	COMM_BASE = 1,
	COMM_BIG_SOLAR = 2,
	COMM_BIG_SHIP = 3,
	COMM_DEFENSIVE_SHIP = 4,
	COMM_FRIENDLY_SHIP = 5,
	COMM_PLAYER = 6,
	COMM_ALL_PLAYERS = 7,
	COMM_PLAYERS_IN_RANGE = 8,
	COMM_PLAYERS_OUT_OF_RANGE = 9,
	COMM_PLAYERS_IN_SYSTEM = 10,
	COMM_PLAYERS_OUT_OF_SYSTEM = 11,
};

// The states of an encounter. EncounterGroup handles 0 - 2; the battle goes
// to the pre battle (8, 9) or straight to the main battle (10, 11), then to
// the loot (12) if it has some, and ends in 5 (success) or 6 (failure: the
// result) and finally 7.
enum EncounterState
{
	ENCOUNTER_START = 0,
	ENCOUNTER_WAIT = 1,					// for MSG_ENCOUNTER_START
	ENCOUNTER_READY = 2,
	ENCOUNTER_BEGIN = 3,
	ENCOUNTER_SUCCESS = 5,
	ENCOUNTER_FAILED = 6,
	ENCOUNTER_DONE = 7,
	ENCOUNTER_TO_PRE_BATTLE = 8,		// the players fly to the pre battle
	ENCOUNTER_PRE_BATTLE = 9,
	ENCOUNTER_TO_MAIN_BATTLE = 10,		// the players fly to the main battle
	ENCOUNTER_MAIN_BATTLE = 11,
	ENCOUNTER_LOOT = 12,				// the critical loot is out
};

// The roles of an encounter's ships (EncounterShipSpawn::role).
enum
{
	SHIP_ROLE_DEFENSIVE = 1,
	SHIP_ROLE_BIG = 2,					// the target of an assassination
};

// What a critical loot is for (VignetteCriticalLoot's types).
enum
{
	LOOT_GOAL_DESTROY = 1,
	LOOT_GOAL_TRACTOR = 2,
	LOOT_GOAL_RETURN = 3,				// bring it back to the offering base
};

// The kinds of an object's loot (EncounterObjectPart::kind).
enum
{
	PART_BONUS_LOOT = 1,
	PART_CRITICAL_LOOT = 2,
};

// The states of an encounter's objects (EncounterObject::state).
enum
{
	OBJECT_ALIVE = 2,
	OBJECT_DESTROYED = 3,
	OBJECT_CARRIED = 4,					// loot in a player's cargo hold
};

// The flags of an encounter's objects (EncounterObject::flags).
enum
{
	OBJECT_INVINCIBLE = 1,				// solars
	OBJECT_TARGET = 2,					// an objective: the players have to destroy it
};

// When a group of ships spawns (EncounterShipGroup::spawn_kind): with the
// group before it (the battle's first group: when the battle starts),
// 'spawn_value' seconds after the battle's start, 'spawn_value' seconds after
// the group before it, or when no more than 'spawn_value' of the encounter's
// ships are alive.
enum
{
	SPAWN_WITH_PREVIOUS = 0,
	SPAWN_AFTER_START = 1,
	SPAWN_AFTER_PREVIOUS = 2,
	SPAWN_SHIPS_LEFT = 3,
};

// The attitude of the encounter's objects to the players when it sets none.
const float ENCOUNTER_NO_ATTITUDE = -2.0f;

// The value of the encounter objectives' nav markers (NavMarker::idsName).
const int OBJECTIVE_MARKER_VALUE = 1101;

// The attitude between the ships of a spawned group and the other groups'
// ships with another attitude to the players.
const float ENCOUNTER_HOSTILE_ATTITUDE = -0.9f;

// The radius of a battle and the one it keeps once the players fight in it.
const float BATTLE_RADIUS = 3500.0f;
const float BATTLE_OUTER_RADIUS = BATTLE_RADIUS + 6000.0f;

// The square of the range of the comm rules "players in range" / "out of
// range" (10 km).
const float BATTLE_COMM_RANGE_SQUARED = 1.0e8f;

// The players' distances from a battle at which it alerts the space
// population, spawns its solars, spawns its ships; the range its ships stay
// in.
const float BATTLE_ALERT_RANGE = 10000.0f;
const float BATTLE_SOLAR_SPAWN_RANGE = 7500.0f;
const float BATTLE_SHIP_SPAWN_RANGE = 2500.0f;
const float BATTLE_STAY_RANGE = 2000.0f;

// The seconds the players have to come back into the battle in multiplayer
// (g_battle_return_time), the end's delay before it reports, the time the
// players near the battle keep flag 4 when it ends.
const float BATTLE_RETURN_TIME_MP = 45.0f;
const float BATTLE_END_DELAY = 5.0f;
const float BATTLE_END_FLAGS_TIME = 120.0f;

// The seconds the players have to come back into a battle (30; the first
// encounter made in multiplayer sets BATTLE_RETURN_TIME_MP).
extern float g_battle_return_time;

// ---- Messages -------------------------------------------------------------

// The messages of the machines to the encounter, and the encounter's own.
extern const unsigned int MSG_SHIP_DESTROYED;		// ShipStateMessage
extern const unsigned int MSG_SHIP_GROUP_DESTROYED;	// ... the last ship of its group
extern const unsigned int MSG_SHIP_LAST_DESTROYED;	// ... the last target of the encounter
extern const unsigned int MSG_SOLAR_DESTROYED;		// SolarStateMessage
extern const unsigned int MSG_LOOT_CREATED;			// LootStateMessage
extern const unsigned int MSG_LOOT_DESTROYED;		// ... it was shot (value: 0)
extern const unsigned int MSG_LOOT_TRACTORED;		// ... value: the ship
extern const unsigned int MSG_LOOT_ALL_GONE;		// ... the last critical loot; value: the ship
extern const unsigned int MSG_LOOT_DOCKED;			// LootPlayerMessage: its carrier docked
extern const unsigned int MSG_LOOT_DROPPED;			// LootStateMessage: back in space; value: the ship
extern const unsigned int MSG_LOOT_VANISHED;		// ... it vanished (value: 0)
extern const unsigned int MSG_DROP_LOOT;			// to the loot machine: put it back in space
extern const unsigned int MSG_RETURN_TIME;			// every 5 s while the players are away
extern const unsigned int MSG_SPAWN_GROUP;			// EncounterValueMessage: a group to spawn now
extern const unsigned int MSG_ENCOUNTER_RULE;		// EncounterRuleMessage
extern const unsigned int MSG_ENCOUNTER_EVENT;		// EncounterEventMessage

// A message about an object.
class SolarStateMessage : public StateMachineMessage
{
public:
	SolarStateMessage(unsigned int type, unsigned int object) : StateMachineMessage(type), object(object)
	{
	}

	StateMachineMessage* clone() const override;

	unsigned int object;
};

class LootStateMessage : public StateMachineMessage
{
public:
	LootStateMessage(unsigned int type, unsigned int object, unsigned int value)
		: StateMachineMessage(type), object(object), value(value)
	{
	}

	StateMachineMessage* clone() const override;

	unsigned int object;
	unsigned int value;
};

// The loot's carrier docked: 'value' the ship, 'target' what it docked with.
class LootPlayerMessage : public LootStateMessage
{
public:
	LootPlayerMessage(unsigned int type, unsigned int object, unsigned int value, unsigned int target)
		: LootStateMessage(type, object, value), target(target)
	{
	}

	StateMachineMessage* clone() const override;

	unsigned int target;
};

class ShipStateMessage : public StateMachineMessage
{
public:
	ShipStateMessage(unsigned int type, int group, unsigned int object)
		: StateMachineMessage(type), group(group), object(object)
	{
	}

	StateMachineMessage* clone() const override;

	int group;
	unsigned int object;
};

// MSG_SPAWN_GROUP: the id of the group.
class EncounterValueMessage : public StateMachineMessage
{
public:
	EncounterValueMessage(unsigned int value);

	StateMachineMessage* clone() const override;

	unsigned int value;
};

// MSG_ENCOUNTER_RULE: a condition whose time has come; the message owns a
// copy of it.
class EncounterRuleMessage : public StateMachineMessage
{
public:
	EncounterRuleMessage(unsigned int type, const GcsCopyableSequence* sequence)
		: StateMachineMessage(type), rule(sequence->clone())
	{
	}

	EncounterRuleMessage(const EncounterRuleMessage& other) : StateMachineMessage(other), rule(other.rule->clone())
	{
	}

	~EncounterRuleMessage()
	{
		delete rule;
	}

	EncounterRuleMessage& operator=(const EncounterRuleMessage&) = delete;

	StateMachineMessage* clone() const override;

	GcsCopyableSequence* rule;
};

// ---- Objectives -----------------------------------------------------------

// The base of the encounter's objectives: a text, made into a mission
// objective of type 7 (a text) for the players.
class EncounterObjectiveBase : public EncounterText
{
public:
	EncounterObjectiveBase() : objective_state(58), type(0)
	{
	}

	virtual EncounterObjectiveBase* clone() const;

	// 1 this, 2 EncounterObjective, 3 EncounterObjectsObjective, 4
	// EncounterTimedObjective.
	virtual int get_kind()
	{
		return 1;
	}

	virtual MissionObjective* create(RandomMission* mission, EncounterGroup* group);

	// The place of the objective (false: none).
	virtual bool get_position(Vector& position)
	{
		return false;
	}

	virtual void set_position(Vector position)
	{
	}

	virtual bool get_system(unsigned int& system)
	{
		return false;
	}

	int get_type() const
	{
		return type;
	}

	int objective_state;				// the mission objective's state (the timed objective 218)
	int type;							// EncounterObjectiveType
};

// An objective at a place: its text gets a nav marker.
class EncounterObjective : public EncounterObjectiveBase
{
public:
	EncounterObjective() : marker()
	{
	}

	// The text's string id and parameters (not the text).
	EncounterObjective(const EncounterText& text);

	const FmtStr* get_text(IEncounterTextParams* params) override;
	EncounterObjectiveBase* clone() const override;

	int get_kind() override
	{
		return 2;
	}

	bool get_position(Vector& position) override;
	void set_position(Vector position) override;
	bool get_system(unsigned int& system) override;
	virtual void set_target(unsigned int system, int ids_name, Vector position);

	FmtStr::NavMarker marker;			// the system, OBJECTIVE_MARKER_VALUE and the position
};

// An objective about objects: they are marked for the players while it runs.
class EncounterObjectsObjective : public EncounterObjective
{
public:
	EncounterObjectsObjective(const EncounterText& text);
	~EncounterObjectsObjective();

	// The text alone, without the marker.
	const FmtStr* get_text(IEncounterTextParams* params) override;
	EncounterObjectiveBase* clone() const override;

	int get_kind() override
	{
		return 3;
	}

	// The objects marked for the players instead of the old ones (the text is
	// built again).
	virtual void set_object_ids(std::vector<unsigned int>& ids, std::vector<MPlayer*>* players, unsigned int system,
		Vector position);

	// ... the alive objects of a list with one of 'flags'.
	virtual void set_objects(EncounterObjectList* objects, std::vector<MPlayer*>* players, unsigned int flags,
		unsigned int system, Vector position);

	std::vector<unsigned int> ids;
	std::vector<MPlayer*>* players;		// the players the objects are marked for
};

// An objective with a time limit (return to the battle): its text gets the
// marker (unless the position is the origin) and the seconds.
class EncounterTimedObjective : public EncounterObjective
{
public:
	EncounterTimedObjective() : time(0)
	{
		objective_state = 218;
	}

	const FmtStr* get_text(IEncounterTextParams* params) override;

	// As shipped: the copy is a plain objective without the time and the
	// marker.
	EncounterObjectiveBase* clone() const override
	{
		return new EncounterObjectiveBase(*this);
	}

	int get_kind() override
	{
		return 4;
	}

	bool get_position(Vector& position) override;
	virtual void set_target(int time, unsigned int system, int ids_name, Vector position);

	int time;
};

// The objectives of a spawner by type; it deletes them.
class EncounterRuleTable : public std::map<int, EncounterObjective*>
{
public:
	EncounterRuleTable()
	{
	}

	EncounterRuleTable(const EncounterRuleTable&) = delete;
	EncounterRuleTable& operator=(const EncounterRuleTable&) = delete;

	~EncounterRuleTable();
};

// ---- Comm conditions --------------------------------------------------------

// A comm line of a condition: 'speaker' says the voice line 'line' to an
// audience of players.
class EncounterCommLine : public GcsPlayerLine
{
public:
	EncounterCommLine();

	bool can_send() override;
	GcsCopyableLine* clone() override;

	// The speaker's voice, asked for once.
	unsigned int get_voice()
	{
		if (voice == 0)
		{
			pub::SpaceObj::GetVoiceID(sender, voice);
		}
		return voice;
	}

	int speaker;						// EncounterCommReceiver 1 - 5
	int audience;						// EncounterCommReceiver 6 - 11
	TString<64> line;					// the voice line (a "<line>-" variant of the speaker's voice)
	bool ready;							// the voice line ids and the text are set
};

// The comm lines an encounter event starts ("comm_sequence"): they are sent
// 'delay' seconds after the event, when all of them can be.
class EncounterCondition : public GcsCopyableSequence
{
public:
	EncounterCondition() : started(false), delay(0.0f), event(0)
	{
	}

	// Started, and every line can be sent.
	bool is_valid() override;

	// A copy with copies of the lines.
	GcsCopyableSequence* clone() const override;

	bool started;
	float delay;
	int event;							// EncounterCommEvent
};

// ---- Descriptions -----------------------------------------------------------

// The loot an object of the encounter carries or a loot it places.
struct EncounterObjectPart : public MissionLoot
{
	EncounterObjectPart() : kind(0), goal(0), critical_loot(nullptr)
	{
	}

	int kind;							// PART_BONUS_LOOT, PART_CRITICAL_LOOT
	int goal;							// a critical loot's LOOT_GOAL_*; not invincible for LOOT_GOAL_DESTROY
	const VignetteCriticalLoot* critical_loot;	// its name and infocard
};

// A ship of a group.
struct EncounterShipSpawn : public MissionShip
{
	EncounterShipSpawn() : name(nullptr), flags(OBJECT_TARGET), role(SHIP_ROLE_DEFENSIVE)
	{
	}

	SpaceNpc npc;
	const NpcRepInfo* name;				// the name to give the ship (an assassination target); null: a new one
	unsigned int flags;					// EncounterObject::flags
	int role;							// SHIP_ROLE_*
	std::vector<EncounterObjectPart> parts;	// its loot
};

// A group of ships a spawner spawns together (a wave).
struct EncounterShipGroup
{
	// The groups are numbered from 1.
	EncounterShipGroup();

	int get_id() const
	{
		return id;
	}

	bool required;						// the battle waits for it to spawn
	bool spawned;
	bool ends_ship_objectives;			// its spawn ends the ship objectives (the target arrives)
	int spawn_kind;						// SPAWN_*
	int spawn_value;					// seconds or ships (-1)
	SystemInfo* system;
	Transform transform;				// the spawn point
	float attitude;						// to the players (ENCOUNTER_NO_ATTITUDE: none; 0.9 friendly, -0.9 hostile)
	TString<48> launch_solar;			// the solar the ships launch from ("": none)
	unsigned int queue;					// SystemInfo::create_ships' queue
	int dock_index;						// the docking point of launch_solar the ships launch from (-1: any)
	ID_String formation;				// "transport_liberty"
	std::vector<EncounterShipSpawn> ships;
	int id;
};

// The groups of a ship spawner.
class EncounterShipGroups : public std::vector<EncounterShipGroup>
{
public:
	// A required group that has not spawned yet.
	bool has_waiting() const
	{
		for (const EncounterShipGroup& group : *this)
		{
			if (group.required && !group.spawned)
			{
				return true;
			}
		}
		return false;
	}
};

// A solar an encounter places.
struct EncounterSolarGroup : public MissionSolar
{
	EncounterSolarGroup() : attitude(ENCOUNTER_NO_ATTITUDE), solar(nullptr), kind(-1), system(0), flags(OBJECT_INVINCIBLE),
		hit_points(-1)
	{
	}

	// The invincibility pub::SpaceObj::SetInvincible gets.
	struct Invincibility
	{
		Invincibility() : health(0.0f), from_players(false)
		{
		}

		float health;
		bool from_players;				// pub::SpaceObj::SetInvincible's from_players (never set: false)
	};

	float attitude;						// to the players (ENCOUNTER_NO_ATTITUDE: none)
	const KillableSolar* solar;			// its name
	int kind;							// the killable solar's kind: 0 the big solar, 1 / 2 defensive
	unsigned int system;
	unsigned int flags;					// EncounterObject::flags
	Invincibility invincible;
	int hit_points;
	std::vector<EncounterObjectPart> parts;	// its loot
};

// What spawns a part of the battle: the comm conditions of the events and
// the objectives by type.
class EncounterSpawner : public MessageHandler
{
public:
	EncounterSpawner();

	void receive_message(StateMachineMessage* message) override
	{
	}

	// The conditions of an event start: each is prepared for the player and a
	// copy of it goes to the encounter, after its delay.
	void start_conditions(int event, EncounterGroup* group, MPlayer* player);

	// The lines of a condition get their speakers and audiences (test_rule)
	// and their voice lines.
	void prepare(EncounterCondition* condition, EncounterGroup* group, MPlayer* player);

	// 'done': the speaker of a line, otherwise its audience; the encounter's
	// test.
	virtual bool test_rule(bool done, EncounterCommLine* rule, EncounterGroup* group, MPlayer* player);

	bool active;						// the spawner is part of the battle
	std::list<EncounterCondition> conditions;
	EncounterRuleTable table;
};

// The ships of a battle: the main battle's (and the base of the pre
// battle's). Its audiences in / out of range are counted from the player (in
// range: strictly less than 10 km); without a player the rule holds.
class BattleShipSpawner : public EncounterSpawner
{
public:
	bool test_rule(bool done, EncounterCommLine* rule, EncounterGroup* group, MPlayer* player) override;

	EncounterShipGroups groups;
	Vector position;
};

// The ships of the pre battle and how it ends.
class PreBattleSpawner : public BattleShipSpawner
{
public:
	PreBattleSpawner() : end_kind(0), end_value(-1)
	{
	}

	int end_kind;						// 1 after 'end_value' seconds, 2 at 'end_value' ships, 3 at 'end_value' percent
	int end_value;
};

// The solars of the main battle. Its audiences in / out of range are counted
// from the player (in range: at most 10 km); without a player the
// encounter's test.
class MainBattleSolarSpawner : public EncounterSpawner
{
public:
	bool test_rule(bool done, EncounterCommLine* rule, EncounterGroup* group, MPlayer* player) override;

	Vector position;
	std::list<EncounterSolarGroup> groups;
};

// The description of a battle (EncounterDesc kinds 1 - 3: destroy solars,
// assassinate a ship, assassinate a solar).
class BattleEncounterDesc : public EncounterDesc
{
public:
	BattleEncounterDesc(int kind);
	virtual ~BattleEncounterDesc();

	bool append_param(int param, FmtStr* text) override;

	// Gives the target's names back to its faction, unless a ship of a group
	// that keeps them is still in space.
	void release_names();

	// The critical loot of the groups' ships: the last one and their count
	// (more than one stops it).
	static void count_loot(EncounterShipGroups& groups, const VignetteCriticalLoot*& loot, int& count);

	// Where the main battle is: at its solars if it has any.
	const Vector& main_position() const
	{
		return main_solars.active ? main_solars.position : main_battle.position;
	}

	EncounterSpawner spawner;			// the encounter's own conditions and objectives
	PreBattleSpawner pre_battle;
	MainBattleSolarSpawner main_solars;
	BattleShipSpawner main_battle;
	NpcRepInfo npc;						// the assassination target's names
};

// The zone of a position for the mission texts: the smallest named zone it
// is in, or else the number of its sector of the nav map (Vignette).
unsigned int GetVignetteZone(SystemInfo* system, const Vector& position);

// ---- The encounter's objects ------------------------------------------------

// What an encounter spawned.
class EncounterObject
{
public:
	EncounterObject() : hostile(true), state(OBJECT_ALIVE), flags(0), attitude(ENCOUNTER_NO_ATTITUDE), object(0),
		npc(nullptr)
	{
	}

	virtual ~EncounterObject()
	{
	}

	unsigned int get_object() const
	{
		return object;
	}

	bool hostile;						// counted by the ship triggers (a ship of the enemy)
	TString<48> name;
	int state;							// OBJECT_ALIVE, OBJECT_DESTROYED, OBJECT_CARRIED
	unsigned int flags;					// OBJECT_INVINCIBLE, OBJECT_TARGET
	float attitude;						// to the players (ENCOUNTER_NO_ATTITUDE: none)
	unsigned int object;				// the space object
	NpcShip* npc;						// a ship's NPC
	std::vector<EncounterObjectPart> parts;	// its loot
};

class EncounterSolar : public EncounterObject
{
public:
	EncounterSolar() : kind(-1), rep(-1)
	{
	}

	int kind;							// EncounterSolarGroup::kind (-1: none)
	int rep;							// its reputation instance
};

class EncounterLoot : public EncounterObject
{
public:
	EncounterLoot() : owner(0), count(0), kind(0), goal(0), client(0), cargo(SUBOBJ_ID_NONE), good(0)
	{
	}

	unsigned int owner;					// the object it came from
	int count;							// what is left of it in space
	int kind;							// EncounterObjectPart::kind
	int goal;							// EncounterObjectPart::goal
	unsigned int client;				// the player who carries it (0: none)
	unsigned short cargo;				// its id in his cargo hold
	unsigned int good;					// the good it became in the cargo hold
};

class EncounterShip : public EncounterObject
{
public:
	EncounterShip() : role(0), group(0)
	{
	}

	int role;							// SHIP_ROLE_* (0: any)
	int group;							// EncounterShipGroup::id
};

// The objects of a machine (it deletes them with delete_all).
class EncounterObjectList : public std::list<EncounterObject*>
{
public:
	void delete_all();

	// By space object / name (null if none).
	EncounterObject* find(unsigned int object);
	EncounterObject* find(TString<48> name);
};

// ---- The machines -------------------------------------------------------

// The base of the machines: they tell the encounter ('owner') about their
// objects.
class EncounterObjectMachine : public StateMachineMessageHandler
{
public:
	EncounterObjectMachine(const unsigned int& owner) : StateMachineMessageHandler(g_message_router), owner(owner)
	{
	}

	unsigned int owner;
};

// The solars: MSG_SOLAR_DESTROYED.
class EncounterSolarMachine : public EncounterObjectMachine
{
public:
	EncounterSolarMachine(unsigned int owner) : EncounterObjectMachine(owner)
	{
	}

	~EncounterSolarMachine();

	bool handle_event(const SMEventData* event, const int& state) override;

	EncounterObject* find(unsigned int object)
	{
		return solars.find(object);
	}

	// The solars of a kind (-1: any) in a state (0: any) with one of the
	// flags (0: any).
	EncounterObjectList find(int kind, int state, unsigned int flags);

	void add(const EncounterSolar& record)
	{
		solars.push_back(new EncounterSolar(record));
	}

	EncounterObjectList solars;
};

// The loot: picked up, destroyed, tractored, carried to a dock, its system
// unloaded; MSG_DROP_LOOT puts loot a player carries back in space.
class EncounterLootMachine : public EncounterObjectMachine
{
public:
	EncounterLootMachine(unsigned int owner) : EncounterObjectMachine(owner)
	{
	}

	~EncounterLootMachine();

	bool handle_event(const SMEventData* event, const int& state) override;

	EncounterObject* find(unsigned int object)
	{
		return loot.find(object);
	}

	// The loot of a goal, kind, owner, state and carrier (0: any).
	EncounterObjectList find(int goal, int kind, unsigned int owner, int state, unsigned int client);

	// A copy of a new record goes into the list; the encounter hears of it
	// (MSG_LOOT_CREATED).
	void add(const EncounterLoot& record);

	EncounterObjectList loot;
};

// The ships: MSG_SHIP_DESTROYED, MSG_SHIP_GROUP_DESTROYED,
// MSG_SHIP_LAST_DESTROYED.
class EncounterShipMachine : public EncounterObjectMachine
{
public:
	EncounterShipMachine(unsigned int owner) : EncounterObjectMachine(owner)
	{
	}

	~EncounterShipMachine();

	bool handle_event(const SMEventData* event, const int& state) override;

	EncounterObject* find(unsigned int object)
	{
		return ships.find(object);
	}

	// The ships of a role, in a state, with one of the flags (0: any).
	EncounterObjectList find(int role, int state, unsigned int flags);

	// The ships of a group (-1: none).
	EncounterObjectList find_group(int group);

	void add(const EncounterShip& record)
	{
		ships.push_back(new EncounterShip(record));
	}

	EncounterObjectList ships;
};

// ---- The ship triggers ----------------------------------------------------

// Fires when no more than 'count' of the hostile ships are alive.
class ShipCountTrigger : public StateTrigger
{
public:
	ShipCountTrigger(unsigned int id, unsigned int receiver, EncounterObjectList* ships, int count)
		: StateTrigger(id, receiver, true, 1.0f), ships(ships), count(count)
	{
	}

	bool on_wait(const SMEventData* event, const int& state) override;
	int count_ships();

	EncounterObjectList* ships;
	int count;
};

// Fires when the health of the hostile ships of a role falls to 'percent'.
class ShipHealthTrigger : public StateTrigger
{
public:
	ShipHealthTrigger(unsigned int id, unsigned int receiver, EncounterObjectList* ships, int percent, int role)
		: StateTrigger(id, receiver, true, 1.0f), ships(ships), percent(percent), role(role)
	{
	}

	bool on_wait(const SMEventData* event, const int& state) override;

	// The lowest health (percent) of the ships of the role alive, -1 if none.
	int lowest_health();

	EncounterObjectList* ships;
	int percent;
	int role;
};

// ---- The battle -----------------------------------------------------------

// The running encounter of a battle description: the pre battle (if it has
// one), the main battle, the critical loot (if any), then the end. The
// players have g_battle_return_time seconds to come back when they leave the
// battle.
class BattleEncounter : public EncounterGroup
{
public:
	BattleEncounter(EncounterDesc* desc) : EncounterGroup(desc), left_time(-1.0f), desc(desc)
	{
	}

	bool handle_event(const SMEventData* event, const int& state) override;

	// The battle is over: its zones go, the ships take their own way, the
	// solars are left behind and the loot is no longer the mission's.
	void clean_up() override;

	// The reward text to the players (those near the battle get flag 4 for a
	// while).
	void on_timeout() override;

	// The marks of the encounter's objects for the players go, and the loot
	// they carry.
	virtual void on_players_changed(std::vector<MPlayer*>* players);

	bool append_param(int param, FmtStr* text) override;

	// Spawns a group of a spawner (once) and arms what spawns the group after
	// it.
	void spawn_group(int id, BattleShipSpawner* spawner, unsigned int trigger);

	// A player came into a system (the description's spawner hears whether it
	// is the encounter's).
	void on_player_entered(unsigned int client, unsigned int system);

	float left_time;					// the game time the players left the battle (-1: they did not)
	EncounterDescRef desc;

private:
	// The handlers of every state and of each state of the battle.
	bool on_any_state(const SMEventData* event);
	bool on_begin(const SMEventData* event);
	bool on_to_pre_battle(const SMEventData* event);
	bool on_pre_battle(const SMEventData* event);
	bool on_to_main_battle(const SMEventData* event);
	bool on_main_battle(const SMEventData* event);
	bool on_loot(const SMEventData* event);
	bool on_end(const SMEventData* event, int state);

	// The message of a trigger of the encounter ('id'), which is removed if
	// it fires only once; null for another event.
	const TriggerMessage* get_trigger(const SMEventData* event, unsigned int id);

	// The player of a trigger's ship.
	MPlayer* get_trigger_player(const TriggerMessage* trigger);

	// Whether the battle may end: no objective is left but the return to the
	// battle (which goes).
	bool clear_for_end();

	// The players fly from the pre battle to the main battle (objective
	// 'type' with the pre battle's guide text).
	void go_to_main_battle(int comm_event);

	// A message to the loot machine: the loot a player carries goes back into
	// space.
	void drop_loot(const EncounterLoot* item);
};

#endif // CONTENT_ENCOUNTERSTATEMACHINE_H
