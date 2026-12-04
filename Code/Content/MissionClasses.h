#pragma once

#ifndef MISSIONCLASSES_H
#define MISSIONCLASSES_H

#include <stdio.h>

#include <list>
#include <map>
#include <string>
#include <utility>
#include <vector>

#include <Common/Costume.h>
#include <Common/FmtStr.h>
#include <Common/ID_String.h>
#include <Common/Personality.h>
#include <Common/StateMachineGroup.h>
#include <Common/TString.h>
#include <DACOM/TSmartPointer.h>
#include <Server/pub.h>
#include <x86math/3dMath.h>

#include "ContentInternal.h"

/*
 * MissionClasses.h
 *
 * The missions of Content.dll:
 *
 *	IDLL
 *	  Mission			every mission: its players and their objectives, its
 *	  |					ships, solars, loot, wings, random encounters and vibes
 *	  |					(the [Msn*] sections of its INI and of the save game)
 *	  +- MissionBase	the scripted story missions (GenericMission,
 *	  |					Mission01a .. Mission13): [Trigger]s of conditions
 *	  |					(Cnd_*) and actions (Act_*), the mission state, rtcs
 *	  +- RandomMission	(+ StateMachineGroup) the random missions of the
 *	     |				mission board: difficulty, reward, the players' group
 *	     +- DestroyMission (ContentClasses.h)
 *
 * and their parts: the objectives a player is shown (MissionObjective and
 * its eight types, ObjectiveList), the per-player record (MissionPlayer) and
 * the records of the mission's sections. Most member names are the offsets
 * they had in the shipped objects (unknownXX) where their meaning is not
 * known; virtual functions likewise (vfXX, by their vtable offset).
 */

class MissionBase;
class TriggerAction;
class TriggerCondition;
struct ObjectDestroyedMessage;
struct SystemEnterMessage;

// What Server.dll sends with CONTROLLER_MSG_WRITE_SAVE (the player's save
// game is written) and CONTROLLER_MSG_CHARACTER_LOADED (it is read).
struct ContentSaveData
{
	unsigned int client;
	FILE* file;
};

struct ContentLoadData
{
	unsigned int client;
	INI_Reader* ini;
};

// ---- Objectives ---------------------------------------------------------

// An objective of a player. CreateObjective makes them by type: 1 a base, 2
// a nav marker, 3 a text (ids), 4 a reputation instance (by its object's
// name) at a nav marker, 5 / 6 an object in a system at a nav marker (5: the
// waypoints of a route), 7 a copied text, 8 a number. What the client shows
// of it is 'objective'.
class MissionObjective
{
public:
	// State 4, the mission's player record.
	MissionObjective(Mission* mission);

	virtual ~MissionObjective()
	{
	}

	// The values of the "type" line of an [NNObjective] section, and back.
	virtual void read(INI_Reader& ini) = 0;
	virtual void write(FILE* file) = 0;

	// Builds the text.
	virtual bool update_text() = 0;

	// The type.
	virtual int get_type() = 0;

	virtual MissionObjective* clone() const = 0;

	// The same type and text.
	virtual bool equals(MissionObjective& other);

	void set_type(int type)
	{
		objective.unknown00 = type;
	}

	bool hidden;							// "hidden", "state = HIDDEN"
	ID_String id;							// "nickname"
	unsigned int ids;						// the text's string id
	int index;								// among the shown objectives; -1: hidden
	Mission* mission;
	MPlayer* player;						// the mission's player record (Mission::owner_player)
	pub::Player::MissionObjective objective;	// the state, the text
};

// Type 1: "type = base, <base>, <ids>"
class BaseObjective : public MissionObjective
{
public:
	BaseObjective(Mission* mission) : MissionObjective(mission)
	{
	}

	void read(INI_Reader& ini) override;
	void write(FILE* file) override;
	bool update_text() override;

	int get_type() override
	{
		return 1;
	}

	MissionObjective* clone() const override
	{
		return new BaseObjective(*this);
	}

	unsigned int base;
};

// Type 2: "type = navmarker, <system>, <ids>, <idsName>, <x>, <y>, <z>"
class NavMarkerObjective : public MissionObjective
{
public:
	NavMarkerObjective(Mission* mission) : MissionObjective(mission)
	{
	}

	void read(INI_Reader& ini) override;
	void write(FILE* file) override;
	bool update_text() override;

	int get_type() override
	{
		return 2;
	}

	MissionObjective* clone() const override
	{
		return new NavMarkerObjective(*this);
	}

	FmtStr::NavMarker marker;
};

// Type 3: "type = ids, <ids>"
class IdsObjective : public MissionObjective
{
public:
	IdsObjective(Mission* mission) : MissionObjective(mission)
	{
	}

	void read(INI_Reader& ini) override;
	void write(FILE* file) override;
	bool update_text() override;

	int get_type() override
	{
		return 3;
	}

	MissionObjective* clone() const override
	{
		return new IdsObjective(*this);
	}
};

// Type 4: "type = rep_inst, <system>, <ids>, <idsName>, <x>, <y>, <z>,
// <object>"
class RepInstObjective : public MissionObjective
{
public:
	RepInstObjective(Mission* mission) : MissionObjective(mission)
	{
	}

	void read(INI_Reader& ini) override;
	void write(FILE* file) override;
	bool update_text() override;

	int get_type() override
	{
		return 4;
	}

	MissionObjective* clone() const override
	{
		return new RepInstObjective(*this);
	}

	TString<48> object;						// a ship, solar or loot of the mission
	FmtStr::NavMarker marker;
};

// Type 5: "<ids>, <system>, <rep>, <idsName>, <marker system>, <x>, <y>,
// <z>" (the nav path objectives of a route).
class ObjectObjective : public MissionObjective
{
public:
	ObjectObjective(Mission* mission) : MissionObjective(mission), rep(-1), system(0)
	{
	}

	void read(INI_Reader& ini) override;
	void write(FILE* file) override;
	bool update_text() override;

	int get_type() override
	{
		return 5;
	}

	MissionObjective* clone() const override
	{
		return new ObjectObjective(*this);
	}

	int rep;								// -1: none
	unsigned int system;
	FmtStr::NavMarker marker;
};

// Type 6: type 5 with another type.
class ObjectObjective6 : public ObjectObjective
{
public:
	ObjectObjective6(Mission* mission) : ObjectObjective(mission)
	{
	}

	int get_type() override
	{
		return 6;
	}

	MissionObjective* clone() const override
	{
		return new ObjectObjective6(*this);
	}
};

// Type 7: a text of its own, copied into the objective's.
class TextObjective : public MissionObjective
{
public:
	TextObjective(Mission* mission) : MissionObjective(mission)
	{
	}

	void read(INI_Reader& ini) override
	{
	}

	void write(FILE* file) override
	{
	}

	bool update_text() override;

	int get_type() override
	{
		return 7;
	}

	MissionObjective* clone() const override
	{
		return new TextObjective(*this);
	}

	FmtStr text;
};

// Type 8: a number in the objective's text.
class NumberObjective : public MissionObjective
{
public:
	NumberObjective(Mission* mission) : MissionObjective(mission)
	{
	}

	void read(INI_Reader& ini) override
	{
	}

	void write(FILE* file) override
	{
	}

	bool update_text() override;

	int get_type() override
	{
		return 8;
	}

	MissionObjective* clone() const override
	{
		return new NumberObjective(*this);
	}

	unsigned int number;
};

// Makes an objective of 'type' for 'mission' into *objective.
bool CreateObjective(int type, Mission* mission, MissionObjective** objective);

// An owning list of objectives: it deletes them.
class ObjectiveList : public std::list<MissionObjective*>
{
public:
	typedef std::list<MissionObjective*> List;

	ObjectiveList();

	ObjectiveList(const ObjectiveList& other)
	{
		*this = other;
	}

	virtual ~ObjectiveList()
	{
		delete_all();
	}

	virtual void vf04()
	{
	}

	virtual List::iterator erase(List::iterator first, List::iterator last)
	{
		return List::erase(first, last);
	}

	virtual List::iterator erase(List::iterator it)
	{
		return List::erase(it);
	}

	void insert(List::iterator where, MissionObjective* objective)
	{
		List::insert(where, objective);
	}

	// Whether an equal objective is in the list.
	bool contains(MissionObjective& objective)
	{
		for (List::iterator it = begin(); it != end(); ++it)
		{
			if ((*it)->equals(objective))
			{
				return true;
			}
		}
		return false;
	}

	// Deletes its objectives, then holds clones of the other's.
	ObjectiveList& operator=(const ObjectiveList& other);

	void delete_all();
	void delete_range(List::iterator first, List::iterator last);
	void insert_clones(List::iterator where, const ObjectiveList& other, Mission* mission);
	MissionObjective* create(int type, Mission* mission);
	void delete_front();
	int front_type();
	MissionObjective* front();
};

// An objective list with an owner (MissionPlayer sets itself).
class ObjectiveListEx : public ObjectiveList
{
public:
	ObjectiveListEx() : owner(nullptr)
	{
	}

	void* owner;
};

// An [NNObjective] section of a saved game into an objective list, and the
// sections of a list written.
void ReadObjective(INI_Reader& ini, Mission* mission, ObjectiveList& objectives);
void WriteObjectives(FILE* file, ObjectiveList& objectives);

// What a Mission keeps per player (Mission::players).
class MissionPlayer
{
public:
	MissionPlayer(unsigned int id, Mission* mission) : id(id), mission(mission), record(FindPlayer(id)),
		in_trade_lane(false), resending(false)
	{
		objectives.owner = this;
	}

	virtual ~MissionPlayer();

	// Sets resending; false deletes objectives28.
	virtual void set_resending(bool flag);
	virtual bool is_resending();

	void clear_objectives();

	// Sends a single objective (type 7, 137) instead of the player's.
	void send_temporary_objective();

	// pub::Player::SetMissionObjectives.
	void send_objectives();

	unsigned int id;						// the player
	ObjectiveListEx objectives;				// owner: this
	Mission* mission;
	MPlayer* record;						// the player's record
	bool in_trade_lane;						// set while the player's ship is in a trade lane (the nav path's first point is dropped once)
	bool resending;							// set: the objectives are sent as they are, objectives28 is not kept
	ObjectiveListEx objectives28;			// copies of the objectives sent with state bit 0x10
};

// ---- The records of a mission's sections ------------------------------------

// A ship of a mission wing: what [MsnShipSave] holds, and the ships of a
// [MsnShip] / [MsnFormation] (MissionFormation::ships).
class MissionShip
{
public:
	MissionShip() : jumper(false), original_jump_flag(false), ol_priority(0), random_name(false), hit_points(-1),
		initial_hit_points(-1), radius(7.0f)
	{
	}

	virtual ~MissionShip()
	{
	}

	TString<48> nickname;					// "nickname"
	ID_String npc_nickname;					// "npc"
	std::list<unsigned int> labels;			// the "label"s (the nickname first)
	bool jumper;							// "jumper"
	bool original_jump_flag;				// "original_jump_flag"
	int ol_priority;						// "ol_priority"
	bool random_name;						// "random_name"
	ID_String init_objectives;				// "init_objectives"
	RefList objectives;						// the stored [MObjective] directives
	ID_String init_metabehavior;			// "init_metabehavior"
	RefPtr<RefCounted> behavior;			// the stored [MetaBehavior]
	std::vector<std::pair<unsigned int, unsigned int>> cargo;		// "cargo": good, count
	int hit_points;							// the hit points to spawn with (-1: full); the save's "hit_pts"
	int initial_hit_points;					// "hit_points" (-1)
	float radius;							// "radius" (7)
};

// An object the mission keeps (Mission::jumpers).
struct MissionOwnedObject
{
	MissionOwnedObject() : object(nullptr), owned(0)
	{
	}

	MissionOwnedObject(ObjDistance* object) : object(object), owned(0)
	{
	}

	ObjDistance* object;					// deleted when it is owned
	unsigned int owned;						// a ship that follows the player through a jump gate: 1 placed next
											// to the player, 2 it jumps after him
};

// The [MsnRandEncSave] of a random encounter.
struct MissionStoredEncounter
{
	// A "ship_type" line: the ship classes, weight 1.
	typedef std::pair<VectorSet<unsigned int>, float> ShipType;
	typedef std::list<ShipType> ShipTypeList;

	MissionStoredEncounter() : leader(-1), num_ships(0), behavior(nullptr), hit_pts(-1)
	{
	}

	ID_String owner;						// "rand_enc_owner"
	int leader;								// the group leader's id (-1)
	Transform transform;					// "orientation", "position": the spawn
	int num_ships;							// "num_ships"
	ShipTypeList ship_types;				// "ship_type", up to END
	std::list<TString<48>> names;			// "names", up to END
	RefList objectives;						// the [MObjective]s
	MetaBehavior* behavior;					// the [MetaBehavior]
	int ol_priority;						// "ol_priority"
	int hit_pts;							// "hit_pts" (-1)
};

// A group of a wing's ships ("<name>_frm<n>" and its leader).
struct MissionWingGroup
{
	ID_String label;
	int leader;
	ID_String member_label;					// the same name: the label the group's ships get
	std::list<int> ships;					// the ships' ids
};

// A [MsnRandEnc] of the mission: its name, whether it is enabled, the
// encounter's parameters and the object that reads them ("TL_Attack":
// TLParams / TLPzr, "SP_Attack": SPParams / SPPzr).
struct MissionRandomEncounter
{
	MissionRandomEncounter() : next_group(0), ships_joined(0)
	{
	}

	TString<32> name;						// "nickname"
	bool enabled;							// "enabled"
	ID_String id;							// the nickname's id
	int next_group;							// the <n> of the next group's "<name>_frm<n>"
	std::list<MissionWingGroup> groups;			// the groups of the wing's ships
	COMPTR<RandomEncounterParams> params;	// "encounter_type"
	COMPTR<RandomEncounterPzr> pzr;
	int ships_joined;						// the ships that joined the wing (the save's "enabled" second value)
};

// A [MsnSolar].
struct MissionSolar
{
	MissionSolar() : id(0), state(0), has_pilot(false), radius(150.0f), archetype(0), system(0), loadout(0),
		vibe(-1), faction(-1), base(0), voice(0), costume_id(0), visit(0)
	{
	}

	bool has_label(const unsigned int& label);

	unsigned int id;						// the object
	int state;								// 1: in space; 2 / 0: destroyed
	pub::AI::Personality personality;		// "pilot"
	bool has_pilot;
	float radius;							// "radius"
	TString<48> name;						// "nickname"
	Transform transform;					// "orientation", "position"
	unsigned int archetype;					// "archetype"
	unsigned int system;					// "system"
	unsigned int loadout;					// "loadout"
	int vibe;								// -1: SolarInfo::vibe before pub::Reputation::Alloc sets it
	unsigned int faction;					// "faction" (-1)
	unsigned int base;						// "base"
	unsigned int voice;						// "voice"
	unsigned int costume_id;				// a costume by id (0: none)
	std::list<unsigned int> labels;			// "label"
	Costume costume;						// "costume"
	FmtStr text;							// "string_id"
	unsigned char visit;					// "visit" (0x80 unknowable)
};

// A [MsnLoot].
struct MissionLoot
{
	MissionLoot() : id(0), state(0), rel_offset(0.0f, 0.0f, 0.0f), rel_pos(false), unknownE8(0),
		cargo_id(SUBOBJ_ID_NONE), mission_loot(false)
	{
	}

	bool has_label(const unsigned int& label);

	TString<48> name;						// "nickname"
	unsigned int id;						// the loot object
	int state;								// 2 / 0: destroyed
	pub::SpaceObj::LootInfo loot;			// "archetype", "string_id", "position" ...
	TString<48> rel_object;					// "rel_pos_obj"
	Vector rel_offset;						// "rel_pos_offset"
	bool rel_pos;
	unsigned int unknownE8;
	std::list<unsigned int> labels;			// "label"
	unsigned short cargo_id;				// the cargo id it became when tractored (SUBOBJ_ID_NONE)
	bool mission_loot;						// the opposite of "can_jettison"
};

// An [Invulnerables] "invulnerable" line: the name, the value, the flag.
struct MissionInvulnerable
{
	MissionInvulnerable(const TString<48>& name, float value, bool flag) : name(name), max_hp_loss(value), allow_player_damage(flag)
	{
	}

	TString<48> name;
	float max_hp_loss;
	bool allow_player_damage;
};

// A [MsnVibeInfo] "vibe": the attitude of one object's reputation towards
// another's (the names or the reputations).
struct MissionVibe
{
	MissionVibe() : from_rep(-1), to_rep(-1), attitude(0.0f)
	{
	}

	MissionVibe(const TString<48>& from, const TString<48>& to, float attitude) : from(from), to(to), attitude(attitude)
	{
	}

	TString<48> from;						// empty: from_rep
	TString<48> to;							// empty: to_rep
	int from_rep;
	int to_rep;
	float attitude;
};

// A [Trigger] of a story mission: its condition (Cnd_*), its actions
// (Act_*), the events the condition listens to (MissionBase::fire_event).
struct MissionTrigger
{
	// The "InitState" values.
	enum State
	{
		ACTIVE = 0,
		INACTIVE = 1,
		COMPLETE = 2,
	};

	MissionTrigger(MissionBase* mission, const ID_String& id) : state(INACTIVE), condition(nullptr),
		mission(mission), repeatable(false), id(id)
	{
	}

	// A condition that holds fires the trigger.
	void fire(int event, const void* data);
	void save(FILE* file);

	// Deletes the condition and the actions.
	void delete_parts();
	void activate();
	void read(INI_Reader& ini);

	int state;
	TriggerCondition* condition;
	std::list<TriggerAction*> actions;
	MissionBase* mission;
	std::vector<int> events;				// the events the condition listens to
	bool repeatable;
	ID_String id;							// the nickname
};

// An "ambi_scene" of the mission state.
struct MissionAmbiScene
{
	MissionAmbiScene() : ambient(-1), room(0), base(0)
	{
	}

	void end_ambient_script()
	{
		if (ambient != static_cast<unsigned long>(-1))
		{
			pub::GF::AmbientScriptDestroy(&ambient);
			ambient = static_cast<unsigned long>(-1);
		}
	}

	TString<128> script;					// the script's name
	unsigned long ambient;					// pub::GF::AmbientScriptCreate's; -1: none
	unsigned int room;
	unsigned int base;						// started when the player enters this base
};

// An "rtc" of the mission state: a scene played in a base room.
struct MissionRtc
{
	MissionRtc() : scene(-1), info(nullptr), played(false), repeatable(false)
	{
	}

	TString<128> file;						// the scene's INI
	int scene;								// BaseInfo::start_scene's id; -1: not running
	SceneInfo* info;
	bool played;
	bool repeatable;						// "rtc = file, repeatable"
};

// What MissionBase::timers counts down: the time left and the action
// executed then.
struct MissionTimer
{
	float time;
	TriggerAction* action;
};

// A mission wing: what [MsnWingSave] holds and its ships (a [MsnShip] /
// [MsnFormation] of the mission's INI).
struct MissionFormation
{
	MissionFormation();

	TString<48> nickname;					// "nickname"
	SystemInfo* system;						// "system"
	Transform transform;					// "orientation", "position"
	float rel_angle;						// "rel_pos": degrees, kept in radians
	TString<48> rel_object;					// "rel_pos"
	float rel_distance;						// "rel_pos" (2500)
	bool rel_pos;
	bool has_orientation;
	TString<48> arrival_object;				// "arrival_obj"'s name
	unsigned int arrival_obj;				// the save's "arrival_obj"
	int arrival_index;						// "arrival_obj"'s second value (-1)
	ID_String formation;					// "formation"
	std::vector<MissionShip> ships;				// "ship"
};

// A nag of the mission scripts (Act_NagDistLeaving / Act_NagDistTowards /
// Act_NagGreet): it says its lines when the mission's events come.
class MissionBaseObject
{
public:
	MissionBaseObject() : object(0), client(0), system(0), voice(0), line(0), name(0), done(false)
	{
	}

	virtual ~MissionBaseObject()
	{
	}

	// An event of the mission (one in 'events'); false when the nag failed
	// the mission.
	virtual bool handle_event(int event, const void* data) = 0;

	// A line: a comm of the object, or a Neural Net message when there is
	// no object.
	virtual void say(const char* line);

	bool wants(int event)
	{
		for (unsigned int wanted : events)
		{
			if (wanted == static_cast<unsigned int>(event))
			{
				return true;
			}
		}
		return false;
	}

	unsigned int object;					// the object that nags
	unsigned int client;					// the mission's player
	unsigned int system;
	const Costume* costume;					// the [NPC]'s space costume, or 0 (not set by the constructor)
	unsigned int voice;
	unsigned int line;						// the nickname id of the last line
	int name;								// the [NPC]'s individual_name, or 1
	bool done;								// the object is dropped from the map
	std::vector<unsigned int> events;		// the events handle_event gets
};

// The nags of a MissionBase by id; they are deleted with the mission.
struct MissionBaseObjects
{
	MissionBaseObjects() : quiet(false)
	{
	}

	// Hands a message of the mission to the nags that want it.
	void handle_message(int message, const void* data);

	// A nag by its id (an old one is deleted).
	void add(unsigned int id, MissionBaseObject* object);

	void delete_objects()
	{
		for (std::map<unsigned int, MissionBaseObject*>::iterator it = objects.begin(); it != objects.end();
			it = objects.erase(it))
		{
			delete it->second;
		}
	}

	std::map<unsigned int, MissionBaseObject*> objects;
	bool quiet;	// the nags say nothing (Act_NagClamp, hold_player)
};

// ---- Mission ------------------------------------------------------------

// Event CONTENT_MSG_SHIP_SYSTEM_ENTER of the story missions' triggers
// (Mission::on_ship_system_enter): a ship entered a system - the player's ship, or a ship of
// the mission that followed him there.
struct ShipSystemEnterEvent
{
	unsigned int ship;
	unsigned int system;
	unsigned int gate;						// the gate it came out of (0: none, or it did not jump)
};

class Mission : public IDLL
{
public:
	Mission(const unsigned int& id, const pub::Controller::CreateParms* parms);
	virtual ~Mission();

	// Once destroyed nothing; otherwise on_message, then pub::Controller::Destroy
	// when the mission is to go.
	void handle_message(int message, const void* data) override;

	// Find or create / find / remove the record of a player.
	virtual MissionPlayer* get_player(unsigned int id);
	virtual MissionPlayer* find_player(unsigned int id);
	virtual void remove_player(MissionPlayer* player);
	virtual void remove_player_id(unsigned int id);
	virtual MissionPlayer* first_player();

	virtual int vf1C()
	{
		return 0;
	}

	virtual int get_mission_system()
	{
		return 0;
	}

	virtual int get_jump_pref()
	{
		return 0;
	}

	virtual int vf28()
	{
		return 0;
	}

	// The nav path objectives (type 5) of a route: they replace the old ones
	// and go after 'after' (null: at the front).
	virtual bool set_route_objectives(SystemInfo* system, std::list<GuideWaypoint>* path, ObjectiveList* objectives, int first_ids,
		int lane_ids, int point_ids, unsigned int target, int first_state, int lane_state, int point_state,
		const std::list<MissionObjective*>::iterator* after);

	virtual bool fail_on_ship_lost()
	{
		return true;
	}

	virtual bool fail_on_member_ship_lost(int)
	{
		return false;
	}

	virtual bool fail_on_solo_ship_lost()
	{
		return true;
	}

	virtual bool fail_on_owner_left()
	{
		return false;
	}

	virtual bool fail_on_member_left(int)
	{
		return false;
	}

	virtual bool vf44()
	{
		return true;
	}

	// The owner: owner_client, owner_player.
	virtual void set_client(unsigned int);
	virtual void update_objective_resend(int message, const void* data);

	virtual void vf50(int, int)
	{
	}

	// The messages.
	virtual void on_message(int message, const void* data);

	// The mission ends (the players removed, the lists cleared, ended
	// set); it ends for the player with success / failure.
	virtual void end_mission();
	virtual void succeed();
	virtual void fail();

	virtual void read_ini(INI_Reader& ini);

	virtual int parse_state(const char*)
	{
		return -1;
	}

	virtual const char* vf6C(int)
	{
		return "NOT_IMPLEMENTED";
	}

	virtual void on_ship_system_enter(const void*)
	{
	}

	void read_ship(INI_Reader& ini, MissionFormation& ship, std::list<MissionFormation>& ships);

	unsigned int find_object_id(const TString<48>& name);
	void clear_objectives();
	void hide_objectives();

	// Every player's objectives.
	void update_objectives();

	// The save game, the random encounters, the vibes.
	void save(FILE* file);
	void load(INI_Reader& ini);
	void read_random_encounter(INI_Reader& ini);
	void save_random_encounters(FILE* file);
	void on_player_left(unsigned int client);	// CONTROLLER_MSG_LOGOUT / _GROUP_MEMBER_REMOVED
	void on_launch(const PlayerLaunchedMessage& message);	// CONTROLLER_MSG_PLAYER_LAUNCHED
	void on_object_destroyed(const ObjectDestroyedMessage& message);	// CONTROLLER_MSG_OBJECT_DESTROYED
	void on_npc_created(NpcShip* npc);			// CONTENT_MSG_NPC_CREATED
	void on_new_leader(NpcShip* const* leaders);	// CONTENT_MSG_NEW_LEADER
	void make_vibes();							// vibes from the objects
	void apply_vibes();							// pub::Reputation::SetAttitude

	// The state of the mission's ships into the save records (stored_formations,
	// stored_encounters, stored_solars), and the ships made again from them (the player
	// launches; false - from a base: the ships get their full hit points).
	void store_objects();
	void restore_objects(bool keep_hit_points);

	MissionOwnedObject* find_owned_ship(const TString<48>& nickname);
	void remove_owned_ship(const unsigned int& ship);
	NpcShip* find_group_ship(const TString<48>& label);
	MissionShip* find_msn_ship(const TString<48>& nickname);
	Costume* find_costume(const TString<48>& nickname);	// 0: none
	NpcShip* find_ship(const unsigned int& ship);
	NpcShip* find_ship(const TString<48>& nickname);
	MissionFormation* find_formation(const TString<48>& nickname);
	NpcShip* find_formation_ship(const TString<48>& nickname);
	unsigned int find_ship_id(const TString<48>& nickname);	// "Player": the player's ship
	MissionSolar* find_solar(const unsigned int& solar);
	MissionSolar* find_solar(const TString<48>& nickname);
	unsigned int find_solar_id(const TString<48>& nickname);	// a [MsnSolar], else the nickname's
	MissionLoot* find_loot(const unsigned int& loot);
	unsigned int find_loot_id(const TString<48>& nickname);
	TString<48> get_object_name(const unsigned int& object);
	void add_ship(NpcShip* const& ship);		// CONTENT_MSG_NPC_CREATED
	void update_wings(int message, const void* data);	// every message but CONTROLLER_MSG_LOGOUT / _GROUP_MEMBER_REMOVED
	void on_jump_gate(const unsigned int& ship);	// CONTROLLER_MSG_SHIP_JUMPED
	void update_jumpers(float delta);			// CONTROLLER_MSG_HEARTBEAT
	void on_player_jumped(const SystemEnterMessage& message);	// CONTROLLER_MSG_SYSTEM_ENTER
	void remove_from_groups(const unsigned int& ship);	// CONTROLLER_MSG_OBJECT_DESTROYED
	bool spawn_solar(const TString<48>& nickname, const Transform* transform);	// CONTROLLER_MSG_PLAYER_LAUNCH
	bool spawn_solar(MissionSolar& solar);
	void add_to_wing(NpcShip* const& ship);	// CONTENT_MSG_NPC_CREATED
	void read_vibe_info(INI_Reader& ini);		// [MsnVibeInfo]
	bool is_docked_client(unsigned int id);		// id is in docked_clients
	void reset_solars();

	// The creators of a [MsnFormation] / [MsnLoot] record.
	void spawn_formation(MissionFormation& formation);
	void spawn_loot(MissionLoot& loot);

	void update_player_objectives(unsigned int player);

	// The story scripts' objective and label helpers: pub::Player::MarkObj,
	// a label of a ship, solar or loot, every player's objective shown or its
	// state set.
	bool mark_obj(unsigned int object, int mark, TString<48> name);
	bool has_label(unsigned int object, const unsigned int& label);
	bool show_objective(const ID_String& objective, bool show);
	void set_objective_state(const ID_String& objective, int state);

	unsigned int id;						// the controller
	MPlayer* owner_player;					// the owner's record
	unsigned int owner_client;				// the owner's client
	int reward;								// "reward"
	float heartbeat;						// pub::Controller::SetHeartbeatInterval
	bool at_save_point;						// set by Act_Save until the save is written: the objects and rtcs are not saved
	bool ended;								// handle_message then destroys the controller
	std::list<MissionOwnedObject> jumpers;	// the ships that follow the player through jump gates ("jumper")
	unsigned int jump_system;				// the system of the player's jump
	unsigned int jump_gate;					// the gate it jumps in through
	bool jumpers_waiting;					// jumpers wait for the player's jump-in to complete
	float jump_in_timer;					// the time since the player's jump-in completed (-1: not counting)
	ID_String unknown38;
	std::map<unsigned int, MissionPlayer*> players;
	FmtStr mission_title;					// "mission_title"; the save's "msn_title"
	FmtStr mission_offer;					// "mission_offer"; the save's "msn_offer"; RandomMission: the info's text
	unsigned char mission_type;				// 7; DestroyMission: the encounter's mission_type (the rm statistics, SetMissionObjectives)
	bool destroyed;
	float resend_timer;						// the time since the objectives were sent: resent after 180 s
	int unknown88;
	std::list<MissionStoredEncounter> stored_encounters;	// [MsnRandEncSave]s: the random encounters' ships stored
	std::list<MissionRandomEncounter> random_encounters;	// [MsnRandEnc]s
	std::map<unsigned int, NpcShip*> npc_ships;	// the mission's NPC ships by object id
	std::list<MissionFormation> formations;		// [MsnShip]s / [MsnFormation]s
	std::list<MissionSolar> solars;			// [MsnSolar]s
	std::list<MissionLoot> loots;			// [MsnLoot]s
	std::vector<unsigned int> docked_clients;	// the clients whose ship docked: its loss is no failure
	std::multimap<unsigned int, unsigned int> label_objects;	// the mission's objects by label (label -> object)
	std::map<unsigned int, RefList> obj_lists;					// [ObjList]s by nickname id
	std::map<unsigned int, RefList> meta_behaviors;	// [MetaBehavior]s by nickname id
	std::list<MissionFormation> stored_formations;	// [MsnWingSave]s: the formations stored
	std::list<TString<48>> stored_solars;	// [MsnSolarSave] "solar_name"s
	std::list<TString<48>> marked_objects;	// [MarkObj] "name"s
	std::list<MissionInvulnerable> invulnerables;	// [Invulnerables]
	std::list<TString<48>> decloaked_objects;	// [Decloaked] "decloaked"s
	std::vector<MissionVibe> vibes;			// [MsnVibeInfo] "vibe"s
	VectorSet<int> vibe_groups;				// the vibes' reputation groups
	std::map<unsigned int, SpaceNpc> npcs;			// the [NPC]s
	std::map<unsigned int, NpcShipArch> npc_ship_archs;	// the npc_ship_file's [NPCShipArch]s
	int jump_in_delay;						// the seconds the jumpers wait after the player's jump-in (3)
};

// ---- MissionBase --------------------------------------------------------

// The mission's nav path (an "nnpath" line of [MissionState]; the "NN"
// objectives): the objectives that lead the player to a target - a position
// in a system, or an object of the mission by name (a ship, loot or solar) -
// through the systems' jump gates (GetNextJump) and trade lanes
// (PlanWaypoints).
struct MissionNavPath
{
	MissionNavPath() : target_position(0.0f, 0.0f, 0.0f), target_id(0), target_radius(0), path_ids(1), arrival_ids(1),
		target_system(0), active(false), path_state(0), timer_id(0), owner(nullptr), has_arrived(false)
	{
	}

	// MissionBase's messages; the state.
	int handle_message(int message, const void* data);
	void save(FILE* file);					// "nnpath"
	void load_path(INI_Reader& ini, Mission* mission);	// "nnpath"

	// The path and its objectives.
	void plan_path();

	// Sends the objectives.
	void send_path_objectives(bool skip_first, bool arrived);
	void reset();

	// Deletes the path's objectives and legs.
	void clear_path()
	{
		objectives.delete_all();
		legs.clear();
	}

	ObjectiveListEx objectives;				// the nav path's objectives
	Vector target_position;					// "nnpath" values 2 - 4; the target object's place once it is found
	unsigned int target_id;					// the target object, found by target_name
	float target_radius;
	TString<48> target_name;				// the target object's name ("nnpath" value 5)
	std::list<GuideWaypoint> legs;			// the path (PlanWaypoints)
	int path_ids;							// "nnpath" value 0: the text of the objectives on the way (1)
	int arrival_ids;						// "nnpath" value 1: the text of the last objective, in the target's system (1)
	unsigned int target_system;				// the target system ("nnpath" value 6)
	bool active;							// a path is set
	int path_state;							// 1 loaded, 2 new, 3 sent, 4 the player is in a trade lane or docked (the path waits), 5 arrived
	unsigned int timer_id;					// the id of the timer that plans the path again
	Mission* owner;							// the mission
	bool has_arrived;						// the player has reached the target once (path_state 5 once)
};

struct MissionRepChangeRequest
{
	MissionRepChangeRequest() : offered(false), pending(false), system(0)
	{
	}

	bool offered;							// the offer's dialog is shown (show_reputation_offer)
	bool pending;							// the request is set and not taken yet
	unsigned int system;					// the system whose entry brings the offer
	VectorSet<unsigned int> groups;			// the reputation groups the player becomes a friend of
};

// The base class of the scripted story missions.
class MissionBase : public Mission
{
public:
	// 'parms' is the story's MissionCreateParms.
	MissionBase(const unsigned int& id, const pub::Controller::CreateParms* parms);
	virtual ~MissionBase();

	void update_objective_resend(int message, const void* data) override;
	void on_message(int message, const void* data) override;
	void end_mission() override;
	void succeed() override;
	void fail() override;
	void read_ini(INI_Reader& ini) override;

	// FAIL 0, SUCCEED 1, NO_STATE 2.
	int parse_state(const char* state) override;
	void on_ship_system_enter(const void* data) override;

	// The result and its text.
	virtual void set_result(int state, int text);
	virtual void update_result();

	void activate_trigger(const unsigned int& id);
	void deactivate_trigger(const unsigned int& id);
	void start_rtc(MissionRtc& rtc);

	// Ends the rtcs.
	void end_rtcs();

	// The player's ship is the camera's (Act_StaticCam) / his again
	// (Act_RevertCam).
	void hold_player();
	void release_player();

	void on_friendly_fire(const AngerMessage* args);	// CONTENT_MSG_FRIENDLY_FIRE
	void fire_event(const int& event, const void* data);
	void update_timers(float time);
	void on_abort_mission(const void* data);			// CONTROLLER_MSG_ABORT_MISSION
	void base_enter(const ControllerArgs& args);		// CONTROLLER_MSG_BASE_ENTER
	void base_exit(const ControllerArgs& args);			// CONTROLLER_MSG_BASE_EXIT
	void on_mission_response(const void* data);			// CONTROLLER_MSG_MISSION_RESPONSE
	void show_reputation_offer(const void* data);		// CONTROLLER_MSG_SYSTEM_ENTER
	void obj_select(const ControllerArgs& args);		// CONTROLLER_MSG_GF_OBJ_SELECTED
	void end_rtc(const TString<128>& file);
	void location_exit(const ControllerArgs& args);		// CONTROLLER_MSG_LOCATION_EXIT
	void on_player_launched(const void* data);			// CONTROLLER_MSG_PLAYER_LAUNCHED
	void on_system_enter(const void* data);				// CONTROLLER_MSG_SYSTEM_ENTER
	void on_mission_started(const void* data);			// CONTENT_MSG_MISSION_STARTED
	void object_destroyed(const void* data);			// CONTROLLER_MSG_OBJECT_DESTROYED
	void save(FILE* file);								// [MissionState], CONTROLLER_MSG_WRITE_SAVE
	void load(INI_Reader& ini);							// CONTROLLER_MSG_CHARACTER_LOADED
	void move_player(const Vector& position, float range);
	void set_pilot_params(NpcShip* ship, int mode);

	// The attitude of a REP_* name (REP_HOSTILE_MAXIMUM .. REP_FRIEND_MAXIMUM,
	// -2 for others).
	float get_rep_value(const TString<64>& name);

	// The vibe of two objects (SetRandomAttitude; the followers of an NPC
	// leader get the same attitude, the solar reputations go into
	// vibe_groups); the attitude.
	float set_vibe(unsigned int object1, unsigned int object2, float min, float max);

	// The triggers active at the start are activated.
	void activate_start_triggers()
	{
		for (std::map<unsigned int, unsigned int>::iterator trigger = start_triggers.begin(); trigger != start_triggers.end();
			++trigger)
		{
			activate_trigger(trigger->first);
		}
	}

	// The first of the triggers to activate (Act_ActTrig) leaves the map and
	// is activated.
	void activate_pending_trigger(std::map<unsigned int, unsigned int>::iterator pending)
	{
		const unsigned int id = pending->first;
		pending_triggers.erase(pending);
		activate_trigger(id);
	}

	void reset_triggers()
	{
		active_triggers.clear();
		for (std::map<unsigned int, MissionTrigger>::iterator it = triggers.begin(); it != triggers.end(); ++it)
		{
			it->second.delete_parts();
		}
		triggers.clear();
	}

	std::map<unsigned int, MissionTrigger> triggers;		// the [Trigger]s by nickname id
	std::list<std::map<unsigned int, MissionTrigger>::iterator> active_triggers;
	std::map<unsigned int, unsigned int> pending_triggers;	// the triggers Act_ActTrig asked for (the key; the value: the trigger that asked), activated after the event
	std::map<unsigned int, unsigned int> start_triggers;	// the triggers active at the start (InitState ACTIVE, or the save game's [TriggerSave]s)
	std::list<MissionTimer> timers;
	MissionBaseObjects nags;								// the nags by id (Act_Nag*); quieted while the player is held
	MissionNavPath nav_path;							// "nnpath"; Act_NNPath
	MissionOwner* story;					// the story (MissionCreateParms::owner)
	int state_num;							// the mission state: 0 failed, 1 succeeded, 2 running (parse_state's FAIL / SUCCEED / NO_STATE); saved as "MissionStateNum" by Mission01a / 01b
	int new_state_num;						// the state set_result asks for; update_result applies it
	bool unknown2B0;
	int unknown2B4;							// the story missions set 7, 8, -, 22200, 32200
	int story_state;						// the story state the mission sets (MissionOwner::mission_event)
	int story_cue;							// "story_cue"; nothing sets it but the constructor (0)
	int unknown2C0;
	int save_strid;							// the text of the save game made when the player accepts the mission
	bool player_held;						// the player's ship is the camera's (hold_player / release_player); not read
	MissionRepChangeRequest rep_request;		// Act_RepChangeRequest
	ID_String save_trigger;					// the trigger of the save point (Act_Save): the one [TriggerSave] written after it
	int result_text;						// the ids of the success / failure / abort text (1: the default 1231 / 1042)
	bool state_loaded;						// a save game's [MissionState] was read: the next base enter / launch sends the objectives (the nav path waits until then)
	std::list<MissionRtc> rtcs;				// "rtc"
	std::list<TString<48>> friendly_fire_excused;
	unsigned int location;					// the room (CONTROLLER_MSG_LOCATION_ENTER)
	float script_time;						// the time of the heartbeats summed (the conditions' delays)
	std::list<MissionAmbiScene> ambi_scenes;	// "ambi_scene"; the destructor ends their ambient scripts
	VectorSet<Costume> player_costumes;		// the costumes of the Player lines (hinted to the client at launch)
};

// ---- RandomMission ------------------------------------------------------

// The random missions of the mission board. The players of the mission are
// the mission owner's group (player_map by client, player_list in the map's
// order, player_names their names; at most 8 count in players_left, the
// players still "alive": dec_players_left counts one down when a player's
// ship is destroyed, at 0 the mission fails). The time (elapsed) runs while
// the owner has a ship up to the info's time_limit (-1: it has run out).
// succeed / mission_failed / player_failed end the mission (success,
// failure, a player leaves: statistics, music, reputation). The constructor
// counts the instances.
class RandomMission : public Mission, public StateMachineGroup
{
public:
	// 'parms' is the mission board's RandomMissionInfo.
	RandomMission(const unsigned int& id, const pub::Controller::CreateParms* parms);
	virtual ~RandomMission();

	MissionPlayer* get_player(unsigned int id) override;

	// The owner: his group joins.
	void set_client(unsigned int) override;

	// To the state machines.
	void on_message(int message, const void* data) override;
	void end_mission() override;

	// Success.
	void succeed() override;

	// The players and their records by client.
	virtual std::vector<MPlayer*>& get_players();
	virtual std::map<unsigned int, MPlayer*>& get_player_map();

	// The objective "n players left" (type 8) of a player; 'changed' when it
	// was set.
	virtual bool update_players_left_objective(MissionPlayer* player, bool& changed);

	// --players_left / ++players_left / players_left.
	virtual int dec_players_left();
	virtual int inc_players_left();
	virtual int get_players_left();

	// Failure; 1: aborted.
	virtual void mission_failed(int result);

	// A player leaves.
	virtual void player_failed(unsigned int player, int reason);

	// Every player's / a player's objectives.
	virtual void refresh_objectives();
	virtual void refresh_player_objectives(unsigned int client);

	// The objective "go to the position" (type 2) / "go to the jump object"
	// (type 5): 'changed' when one was added or removed.
	virtual bool update_position_objective(MissionPlayer* player, bool& changed);
	virtual bool update_route_objectives(MissionPlayer* player, bool& changed);

	// The reputation change of a player with a faction (once per player name
	// and faction, unless 'always'), and of every player.
	virtual void change_player_rep_once(unsigned int client, unsigned int faction, float amount, bool always, bool empathy);
	virtual void change_player_rep(unsigned int client, unsigned int faction, float amount);
	virtual void change_all_players_rep_once(unsigned int faction, float amount, bool empathy);
	virtual void change_all_players_rep(unsigned int faction, float amount);

	bool handle_event(const SMEventData* event, const int& state) override;

	void add_player(unsigned int client);							// CONTROLLER_MSG_CHARACTER_LOADED
	void update_location(unsigned int client, unsigned int system);	// CONTROLLER_MSG_SYSTEM_ENTER, _PLAYER_LAUNCHED
	void group_left(const unsigned int& client);					// CONTROLLER_MSG_ABORT_MISSION
	void join(unsigned int client);									// CONTROLLER_MSG_GROUP_MEMBER_ADDED
	bool has_rep_change(unsigned int client, unsigned int faction);
	void player_leaves(unsigned int client, int reason);			// CONTROLLER_MSG_LOGOUT / _GROUP_MEMBER_REMOVED

	// The systems whose objects the missions loaded (LoadPendingSystem /
	// UnloadPendingSystems).
	static std::list<unsigned int> loaded_systems;

	std::multimap<std::wstring, int> rep_changes;	// player name -> faction of a reputation change
	RefPtr<RandomMissionInfo> info;
	std::vector<MPlayer*> player_list;		// the players' records, in player_map's order
	std::map<unsigned int, MPlayer*> player_map;	// client -> the player's record
	int players_left;						// the players still in the mission, at most 8 count
	VectorSet<std::wstring> player_names;	// the names of the players that joined (one count each in players_left)
	float elapsed;							// the mission's clock while the owner has a ship (multiplayer: always); -1: it has run out
	int unknown238;
	int failure_reason;						// the reason the mission failed (DestroyMission: the failed encounter's EncounterTimerMessage value)
};

#endif // MISSIONCLASSES_H
