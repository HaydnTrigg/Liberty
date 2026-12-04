#pragma once

#ifndef MISSIONSCRIPT_H
#define MISSIONSCRIPT_H

#include <stdio.h>

#include <list>
#include <vector>

#include <Common/Costume.h>
#include <Common/EquipDesc.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <Server/pub.h>
#include <x86math/3dMath.h>

#include "MissionClasses.h"
#include "PlayerClasses.h"

/*
 * MissionScript.h
 *
 * The scripts of the story missions (MissionBase, MissionClasses.h): the
 * [Trigger] sections of a mission's INI. A trigger (MissionTrigger) has
 * one condition (a Cnd_* line: TriggerCondition) and any number of actions
 * (Act_* lines: TriggerAction). While the trigger is active, every event of
 * the mission (a controller message, a content message or the heartbeat) goes
 * to its condition; when the condition holds, the actions are executed.
 *
 * The class names are the INI keys MissionTrigger::read compares. The
 * members are named after the values of the INI line or what the code does
 * with them; unknownXX (the offset it had in the shipped object) where that
 * is not known. The classes are private to Content.dll: their layouts are
 * free.
 */

// ---- The data of the mission's events -----------------------------------
//
// The controller messages' data are Server's (<Server/ControllerMessages.h>,
// <Server/Space/SpaceMessages.h>), the content messages' ContentInternal.h's.

// ---- Triggers -----------------------------------------------------------

// The condition of a trigger.
class TriggerCondition
{
public:
	TriggerCondition(MissionBase* mission) : mission(mission)
	{
	}

	virtual ~TriggerCondition()
	{
	}

	// The values of the Cnd_ line.
	virtual void read(INI_Reader& ini) = 0;

	// An event of the mission: does the condition hold?
	virtual bool test(int event, const void* data) = 0;

	// The trigger becomes active / inactive.
	virtual void activate()
	{
	}

	virtual void deactivate()
	{
	}

	// The condition's state in [TriggerSave].
	virtual void save(FILE* file)
	{
	}

	virtual void load(INI_Reader& ini)
	{
	}

	void set_trigger(const ID_String& id)
	{
		trigger = id;
	}

	MissionBase* mission;
	ID_String trigger;						// the nickname of the trigger
};

// An action of a trigger.
class TriggerAction
{
public:
	TriggerAction(MissionBase* mission) : mission(mission)
	{
	}

	virtual ~TriggerAction()
	{
	}

	// The values of the Act_ line.
	virtual void read(INI_Reader& ini) = 0;

	// The trigger fires (the callers ignore the result).
	virtual bool execute() = 0;

	void set_trigger(const ID_String& id)
	{
		trigger = id;
	}

	MissionBase* mission;
	ID_String trigger;						// the nickname of the trigger
};

// ---- Conditions ---------------------------------------------------------

// CONTROLLER_MSG_BASE_ENTER: the player docked at the base (0: "ANY").
class Cnd_BaseEnter : public TriggerCondition
{
public:
	Cnd_BaseEnter(MissionBase* mission) : TriggerCondition(mission), base(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int base;
};

// CONTROLLER_MSG_BASE_EXIT: the player leaves the base (0: "ANY").
class Cnd_BaseExit : public TriggerCondition
{
public:
	Cnd_BaseExit(MissionBase* mission) : TriggerCondition(mission), base(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int base;
};

// CONTROLLER_MSG_SCAN_CARGO.
class Cnd_CargoScanned : public TriggerCondition
{
public:
	Cnd_CargoScanned(MissionBase* mission) : TriggerCondition(mission), scanner(""), scanned(""), scanner_id(0),
		scanned_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	TString<48> scanner;					// "none": any
	TString<48> scanned;					// "none": any
	unsigned int scanner_id;
	unsigned int scanned_id;
};

// CONTROLLER_MSG_GF_OBJ_SELECTED: a character is selected in a room.
class Cnd_CharSelect : public TriggerCondition
{
public:
	Cnd_CharSelect(MissionBase* mission) : TriggerCondition(mission), location(0), fixture(""), base(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int location;					// the room (pub::GF::FindLocation)
	TString<32> fixture;					// where the character stands
	unsigned int base;
};

// CONTROLLER_MSG_COMM_COMPLETE.
class Cnd_CommComplete : public TriggerCondition
{
public:
	Cnd_CommComplete(MissionBase* mission) : TriggerCondition(mission), sender(""), comm(0), sender_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	TString<48> sender;
	unsigned int comm;						// pub::GetNicknameId
	unsigned int sender_id;
};

// The heartbeat: an object's side of a plane.
class Cnd_CmpToPlane : public TriggerCondition
{
public:
	Cnd_CmpToPlane(MissionBase* mission) : TriggerCondition(mission), object(""), object_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	TString<48> object;
	Vector normal;							// the plane
	float offset;							// the plane's d
	int side;								// 0 "inside", 1 "outside"
	unsigned int object_id;
};

// CONTROLLER_MSG_OBJECT_DESTROYED (Server's ObjectDestroyedMessage).
class Cnd_Destroyed : public TriggerCondition
{
public:
	Cnd_Destroyed(MissionBase* mission) : TriggerCondition(mission), expected(-1), killer(""), killer_id(0), kind(998)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	int count;								// [TriggerSave]
	int expected;							// -1: all
	ID_String object;
	TString<48> killer;
	unsigned int killer_id;
	int kind;								// EXPLODE 1, SILENT 0, ALL 999, ALL_IGNORE_LANDING 998
};

// The heartbeat: an object crosses a circle.
class Cnd_DistCircle : public TriggerCondition
{
public:
	Cnd_DistCircle(MissionBase* mission) : TriggerCondition(mission), circle_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	TString<48> object;
	TString<48> circle;
	unsigned int circle_id;
	Vector last;
	Vector center;
	Vector normal;
	float radius;
	float plane;
};

// The heartbeat: the distance of two objects.
class Cnd_DistShip : public TriggerCondition
{
public:
	Cnd_DistShip(MissionBase* mission) : TriggerCondition(mission), object(""), other(""), inside(false), duration(0.0f),
		tick(0), object_id(0), other_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	TString<48> object;
	TString<48> other;
	float distance;							// squared
	bool inside;
	float time_left;
	float duration;
	int tick;								// TICK_ALWAYS 0, TICK_TOWARDS 1, TICK_AWAY 2
	float last;								// the last squared distance
	unsigned int object_id;
	unsigned int other_id;
	int unknown94;
};

// The heartbeat: the distance of an object from a position.
class Cnd_DistVec : public TriggerCondition
{
public:
	Cnd_DistVec(MissionBase* mission) : TriggerCondition(mission), object(""), inside(false), duration(0.0f), tick(0),
		object_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	Vector position;
	TString<48> object;
	float distance;							// squared
	bool inside;
	float time_left;
	float duration;
	int tick;								// TICK_ALWAYS 0, TICK_TOWARDS 1, TICK_AWAY 2
	float last;								// the last squared distance
	unsigned int object_id;
	int unknown68;
};

// The heartbeat: the distance of the ships of a label from a position.
class Cnd_DistVecLbl : public TriggerCondition
{
public:
	Cnd_DistVecLbl(MissionBase* mission) : TriggerCondition(mission), inside(false), duration(0.0f)
	{
		label.id = 0;
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	// One ship / every ship of the label.
	bool test_any(float time);
	bool test_all(float time);

	Vector position;
	ID_String label;
	float distance;							// squared
	bool inside;
	bool any;
	float time_left;
	float duration;
	int unknown2C;
};

// CONTENT_MSG_ENCOUNTER_LAUNCHED: an encounter of the mission has launched.
class Cnd_EncLaunched : public TriggerCondition
{
public:
	Cnd_EncLaunched(MissionBase* mission) : TriggerCondition(mission)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	ID_String encounter;
};

// The heartbeat: the player has a mission or not.
class Cnd_HasMsn : public TriggerCondition
{
public:
	Cnd_HasMsn(MissionBase* mission) : TriggerCondition(mission)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	int has;								// "yes" 0, "no" 1
};

// CONTROLLER_MSG_DAMAGE (Server's DamageMessage): the health of an object.
class Cnd_HealthDec : public TriggerCondition
{
public:
	Cnd_HealthDec(MissionBase* mission) : TriggerCondition(mission), object(""), attacker(""), object_id(0),
		attacker_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	TString<48> object;
	TString<48> attacker;
	float health;							// relative
	unsigned int object_id;
	unsigned int attacker_id;
};

// The heartbeat: the player is in space or not.
class Cnd_InSpace : public TriggerCondition
{
public:
	Cnd_InSpace(MissionBase* mission) : TriggerCondition(mission), in_space(true)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	bool in_space;
};

// The heartbeat: an object is in a trade lane or not.
class Cnd_InTradelane : public TriggerCondition
{
public:
	Cnd_InTradelane(MissionBase* mission) : TriggerCondition(mission), in_lane(true)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	TString<48> object;
	bool in_lane;
};

// The heartbeat: an object is in a zone of a kind or not.
class Cnd_InZone : public TriggerCondition
{
public:
	Cnd_InZone(MissionBase* mission) : TriggerCondition(mission), inside(true), zone_type(0), object_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	bool inside;
	unsigned int zone_type;					// zone property bits: OBJECT_ZONE .. DUST_ZONE
	TString<48> object;
	unsigned int object_id;
};

// CONTENT_MSG_JUMPGATE_ACTIVATED: a jump gate was activated.
class Cnd_JumpgateAct : public TriggerCondition
{
public:
	Cnd_JumpgateAct(MissionBase* mission) : TriggerCondition(mission), gate(""), gate_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	TString<48> gate;
	unsigned int gate_id;
};

// CONTROLLER_MSG_JUMP_IN_COMPLETE (0: "ANY").
class Cnd_JumpInComplete : public TriggerCondition
{
public:
	Cnd_JumpInComplete(MissionBase* mission) : TriggerCondition(mission), system(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int system;
};

// CONTROLLER_MSG_LAUNCH_COMPLETE.
class Cnd_LaunchComplete : public TriggerCondition
{
public:
	Cnd_LaunchComplete(MissionBase* mission) : TriggerCondition(mission), base_id(0), ship_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	TString<48> base;
	TString<48> ship;
	unsigned int base_id;
	unsigned int ship_id;
};

// CONTROLLER_MSG_LOCATION_ENTER.
class Cnd_LocEnter : public TriggerCondition
{
public:
	Cnd_LocEnter(MissionBase* mission) : TriggerCondition(mission), location(0), base(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int location;
	unsigned int base;
};

// CONTROLLER_MSG_LOCATION_EXIT.
class Cnd_LocExit : public TriggerCondition
{
public:
	Cnd_LocExit(MissionBase* mission) : TriggerCondition(mission), location(0), base(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int location;
	unsigned int base;
};

// CONTROLLER_MSG_TRACTORED: loot was tractored in.
class Cnd_LootAcquired : public TriggerCondition
{
public:
	Cnd_LootAcquired(MissionBase* mission) : TriggerCondition(mission), amount(-1)
	{
		loot.id = 0;
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	ID_String loot;
	TString<48> ship;
	int count;
	int amount;								// -1: all
};

// CONTROLLER_MSG_MISSION_RESPONSE (<Server/ControllerMessages.h>'s MissionResponseMessage).
class Cnd_MsnResponse : public TriggerCondition
{
public:
	Cnd_MsnResponse(MissionBase* mission) : TriggerCondition(mission)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	int response;							// "accept" 0, "reject" 1
};

// An NPC of Cnd_NPCSystemEnter's / Cnd_NPCSystemExit's lists and the system
// it was seen in.
struct CndNpcEntry
{
	CndNpcEntry(const TString<48>& name) : name(name), system(0)
	{
	}

	TString<48> name;
	unsigned int system;
};

// The NPCs of the line have arrived in the system (ANY: every system):
// events CONTENT_MSG_SHIP_SYSTEM_ENTER (a ship entered the system:
// ShipSystemEnterEvent), CONTENT_MSG_NPC_CREATED (NpcShip* const&) and the
// heartbeat (the delay before the condition holds).
class Cnd_NPCSystemEnter : public TriggerCondition
{
public:
	Cnd_NPCSystemEnter(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	std::list<CndNpcEntry> npcs;			// the line's NPCs, "Player" last
	std::list<CndNpcEntry> expected;		// the save game's NPCs not created yet: CONTENT_MSG_NPC_CREATED removes them
	std::list<CndNpcEntry> tracked;			// the NPCs tracked and their systems: activate copies npcs; the save game's
	unsigned int system;
	bool any;								// "ANY"
	bool waiting;							// the delay runs
	float start;							// the mission's time when the delay started
	float elapsed;
	float delay;							// 2 s after the last NPC was created, 10 s after the player jumped
	bool same_system;						// the save game's NPCs are all in one system
};

// CONTENT_MSG_NPC_SYSTEM_EXIT: the NPCs of the line have left the system.
class Cnd_NPCSystemExit : public TriggerCondition
{
public:
	Cnd_NPCSystemExit(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	std::list<CndNpcEntry> npcs;			// the line's NPCs
	std::list<CndNpcEntry> expected;		// the save game's NPCs not found yet (a copy of tracked after a load)
	std::list<CndNpcEntry> tracked;			// the NPCs tracked and their systems: activate copies npcs; the save game's
	unsigned int system;
	bool any;								// "ANY"
};

// CONTROLLER_MSG_PLAYER_LAUNCH.
class Cnd_PlayerLaunch : public TriggerCondition
{
public:
	Cnd_PlayerLaunch(MissionBase* mission) : TriggerCondition(mission)
	{
	}

	void read(INI_Reader& ini) override
	{
	}

	bool test(int event, const void* data) override;
};

// CONTROLLER_MSG_MANEUVER: the player's maneuver.
class Cnd_PlayerManeuver : public TriggerCondition
{
public:
	Cnd_PlayerManeuver(MissionBase* mission) : TriggerCondition(mission), target(""), inverse(false), target_id(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	int maneuver;
	TString<48> target;
	bool inverse;	// the target is "inverse": the condition holds while the player does not fly the maneuver
	unsigned int target_id;
};

// CONTROLLER_MSG_POPUP_DIALOG: the button the player chose.
class Cnd_PopUpDialog : public TriggerCondition
{
public:
	Cnd_PopUpDialog(MissionBase* mission) : TriggerCondition(mission), button(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	int button;
};

// CONTROLLER_MSG_DAMAGE (Server's DamageMessage): hits on an object.
class Cnd_ProjHit : public TriggerCondition
{
public:
	Cnd_ProjHit(MissionBase* mission) : TriggerCondition(mission), target(""), source(""), hits(1), target_id(0),
		source_id(0), count(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	TString<48> target;
	TString<48> source;
	int hits;
	unsigned int target_id;
	unsigned int source_id;
	int count;								// [TriggerSave]
};

// CONTROLLER_MSG_DAMAGE: hits of a ship on the objects of a label.
class Cnd_ProjHitShipToLbl : public TriggerCondition
{
public:
	Cnd_ProjHitShipToLbl(MissionBase* mission) : TriggerCondition(mission), hits(1), source_id(0), count(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	ID_String label;
	TString<48> source;
	int hits;
	unsigned int source_id;
	int count;								// [TriggerSave]
};

// CONTROLLER_MSG_RTC_DONE (ControllerArgPair: arg2 the scene).
class Cnd_RTCDone : public TriggerCondition
{
public:
	Cnd_RTCDone(MissionBase* mission) : TriggerCondition(mission)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	TString<128> rtc;
};

// CONTENT_MSG_RUMOR_HEARD (RumorHeardMessage).
class Cnd_RumorHeard : public TriggerCondition
{
public:
	Cnd_RumorHeard(MissionBase* mission) : TriggerCondition(mission), location(0), base(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int location;
	TString<32> fixture;
	unsigned int base;
};

// CONTROLLER_MSG_PLAYER_LAUNCHED (0: any system).
class Cnd_SpaceEnter : public TriggerCondition
{
public:
	Cnd_SpaceEnter(MissionBase* mission) : TriggerCondition(mission), system(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int system;
};

// CONTROLLER_MSG_PLAYER_SHIP_DESTROYED (0: any system).
class Cnd_SpaceExit : public TriggerCondition
{
public:
	Cnd_SpaceExit(MissionBase* mission) : TriggerCondition(mission), system(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int system;
};

// CONTROLLER_MSG_SYSTEM_ENTER.
class Cnd_SystemEnter : public TriggerCondition
{
public:
	Cnd_SystemEnter(MissionBase* mission) : TriggerCondition(mission), from_system(0), system(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int from_system;				// 0: any
	unsigned int system;
};

// CONTROLLER_MSG_SYSTEM_EXIT.
class Cnd_SystemExit : public TriggerCondition
{
public:
	Cnd_SystemExit(MissionBase* mission) : TriggerCondition(mission), system(0), to_system(0)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	unsigned int system;
	unsigned int to_system;					// 0: any
};

// CONTENT_MSG_SHIP_TETHER (ShipTetherMessage).
class Cnd_TetherBroke : public TriggerCondition
{
public:
	Cnd_TetherBroke(MissionBase* mission) : TriggerCondition(mission), ship(""), other(""), ship_id(0), other_id(0),
		tethered(false), distance(0.0f), inner_distance(0.0f), duration(0.0f), time_apart(0.0f)
	{
	}

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	TString<48> ship;
	TString<48> other;
	unsigned int ship_id;
	unsigned int other_id;
	bool tethered;
	float distance;							// squared
	float inner_distance;					// squared; nearer than this the time runs only while they do not come nearer
	float last_distance;					// the last squared distance
	float duration;
	float time_apart;						// how long they have been too far apart (against duration)
	float last_time;						// the mission time of the last test (script_time)
};

// The heartbeat: a time has passed.
class Cnd_Timer : public TriggerCondition
{
public:
	Cnd_Timer(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;
	void save(FILE* file) override;
	void load(INI_Reader& ini) override;

	float elapsed;							// [TriggerSave]
	float time;
	bool run_on_base;						// "RUN_ON_BASE": true, "RUN_IN_SPACE_ONLY": false
};

// CONTROLLER_MSG_TRADELANE_ENTER (TradelaneMessage).
class Cnd_TLEntered : public TriggerCondition
{
public:
	Cnd_TLEntered(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	TString<48> ship;
	TString<48> ring;
	TString<48> other_ring;
	unsigned int ship_id;
	unsigned int ring_id;
	unsigned int other_ring_id;
};

// CONTROLLER_MSG_TRADELANE_LEAVE (TradelaneMessage).
class Cnd_TLExited : public TriggerCondition
{
public:
	Cnd_TLExited(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	TString<48> ship;
	TString<48> ring;						// "ANY": any
	TString<48> other_ring;
	unsigned int ship_id;
	unsigned int other_ring_id;
	unsigned int ring_id;
};

// The heartbeat: always.
class Cnd_True : public TriggerCondition
{
public:
	Cnd_True(MissionBase* mission);

	void read(INI_Reader& ini) override
	{
	}

	bool test(int event, const void* data) override;
};

// The trigger's state is ACTIVE / INACTIVE / COMPLETE, or ON (active) / OFF
// (inactive or complete).
class Cnd_WatchTrigger : public TriggerCondition
{
public:
	Cnd_WatchTrigger(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;

	ID_String watched;						// the trigger watched
	ID_String state;
};

// The attitude of 'object' towards 'other' is below / above / at the value (a
// number or a REP_* name).
class Cnd_WatchVibe : public TriggerCondition
{
public:
	Cnd_WatchVibe(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool test(int event, const void* data) override;
	void activate() override;

	int compare;							// "lt" 0, "gt" 1, "eq" 2
	TString<48> object;
	TString<48> other;
	unsigned int object_id;
	unsigned int other_id;
	float value;
};

// ---- Actions ------------------------------------------------------------

// "Act_ActTrig = trigger"
class Act_ActTrig : public TriggerAction
{
public:
	Act_ActTrig(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String target;
};

// "Act_AddAmbient = script, room, base": an ambient script of the mission
// state (MissionBase::ambi_scenes).
class Act_AddAmbient : public TriggerAction
{
public:
	Act_AddAmbient(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	MissionAmbiScene scene;
};

// "Act_AddRTC = file [, repeatable]": an rtc of the mission state
// (MissionBase::rtcs).
class Act_AddRTC : public TriggerAction
{
public:
	Act_AddRTC(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<128> file;
	bool repeatable;
};

// "Act_AdjAcct = amount": the player's cash.
class Act_AdjAcct : public TriggerAction
{
public:
	Act_AdjAcct(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	int amount;
};

// "Act_AdjHealth = label, amount": every object of the label gets 'amount'
// more relative health (clipped to 0 - 1).
class Act_AdjHealth : public TriggerAction
{
public:
	Act_AdjHealth(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String label;
	float amount;
};

// "Act_CallThorn = script [, object]" or "Act_CallThorn = script, x, y, z":
// a space script (pub::SpaceObj::RequestSpaceScript) on the object or at the
// position.
class Act_CallThorn : public TriggerAction
{
public:
	Act_CallThorn(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> object;						// "Player" if none
	TString<128> script;
	Vector position;
	unsigned int mode;						// 1 the object, 2 the position
};

// "Act_ChangeState = SUCCEED / FAIL [, text]": the mission ends.
class Act_ChangeState : public TriggerAction
{
public:
	Act_ChangeState(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	int state;								// -1
	int text;								// 1
};

// "Act_Cloak = label, on / off": the cloaks of the label's ships (the
// decloaked ones are listed in Mission::decloaked_objects).
class Act_Cloak : public TriggerAction
{
public:
	Act_Cloak(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> label;
	bool cloak;
};

// "Act_DeactTrig = trigger"
class Act_DeactTrig : public TriggerAction
{
public:
	Act_DeactTrig(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String target;
};

// "Act_DebugMsg = text": nothing.
class Act_DebugMsg : public TriggerAction
{
public:
	Act_DebugMsg(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<128> text;
};

// "Act_Destroy = object [, EXPLODE / SILENT]"
class Act_Destroy : public TriggerAction
{
public:
	Act_Destroy(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> object;
	DestroyType type;						// EXPLODE: FUSE, SILENT: VANISH
};

// "Act_DisableEnc = encounter": a [MsnRandEnc] of the mission
// (Mission::random_encounters) is disabled.
class Act_DisableEnc : public TriggerAction
{
public:
	Act_DisableEnc(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<32> encounter;
};

// "Act_DisableFriendlyFire = name, name ...": the names join the mission's
// excused friendly fire (MissionBase::friendly_fire_excused).
class Act_DisableFriendlyFire : public TriggerAction
{
public:
	Act_DisableFriendlyFire(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	std::list<TString<48>> names;
};

// "Act_DisableTradelane = ring": the ring's shields are drained.
class Act_DisableTradelane : public TriggerAction
{
public:
	Act_DisableTradelane(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int ring;
};

// "Act_DockRequest = target": the player's ship asks to dock.
class Act_DockRequest : public TriggerAction
{
public:
	Act_DockRequest(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int target;
	ID_String unknown10;
};

// "Act_EnableEnc = encounter": a [MsnRandEnc] of the mission is enabled (its
// parameters reset).
class Act_EnableEnc : public TriggerAction
{
public:
	Act_EnableEnc(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<32> encounter;
};

// "Act_EnableManeuver = behavior, on"
class Act_EnableManeuver : public TriggerAction
{
public:
	Act_EnableManeuver(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	int maneuver;							// BehaviorTypes::get_behavior_id; -1
	bool enable;							// true
};

// "Act_EtherComm = voice, name, sender, line, priority, head, body,
// accessories ...": a comm line from nowhere (the costume joins the mission's
// costumes, MissionBase::player_costumes).
class Act_EtherComm : public TriggerAction
{
public:
	Act_EtherComm(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> sender;						// the name the line comes from (Mission::find_ship_id)
	Costume costume;
	unsigned int voice;
	unsigned int name;						// the ids of the sender's name shown with the line (pub::SpaceObj::SendComm's name)
	unsigned int line;
	int priority;							// -1 or 1 .. 10
};

// "Act_ForceLand = base": the player lands.
class Act_ForceLand : public TriggerAction
{
public:
	Act_ForceLand(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int base;
};

// "Act_GCSClamp = on": the NPC comm lines (SetGcsDisabled).
class Act_GCSClamp : public TriggerAction
{
public:
	Act_GCSClamp(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool clamp;
};

// "Act_GiveMB = ship, meta behaviour": a [MetaBehavior] of the mission
// (Mission::meta_behaviors) for an NPC ship.
class Act_GiveMB : public TriggerAction
{
public:
	Act_GiveMB(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> ship;
	ID_String behavior;
};

// "Act_GiveNNObjs": the players' objectives are sent again.
class Act_GiveNNObjs : public TriggerAction
{
public:
	Act_GiveNNObjs(MissionBase* mission);

	void read(INI_Reader& ini) override
	{
	}

	bool execute() override;
};

// "Act_GiveObjList = ship / Player, objective list": an [ObjList] of the
// mission (Mission::obj_lists) as the ship's directives.
class Act_GiveObjList : public TriggerAction
{
public:
	Act_GiveObjList(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> ship;
	ID_String list;
};

// "Act_HostileClamp = on" (SetHostileClamp: the value is stored negated).
class Act_HostileClamp : public TriggerAction
{
public:
	Act_HostileClamp(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool clamp;								// true
};

// "Act_Invulnerable = object, on [, flag [, value]]"
class Act_Invulnerable : public TriggerAction
{
public:
	Act_Invulnerable(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> object;
	bool invulnerable;
	bool allow_player_damage;
	float max_hp_loss;
};

// "Act_Jumper = label, on": the ships of the label follow the player through
// jump gates (or not).
class Act_Jumper : public TriggerAction
{
public:
	Act_Jumper(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String label;
	bool jumper;
};

// "Act_LightFuse = object, fuse [, delay]"
class Act_LightFuse : public TriggerAction
{
public:
	Act_LightFuse(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<64> fuse;
	TString<48> object;
	float delay;
};

// "Act_LockDock = Player / Everyone, gate, lock / unlock"
class Act_LockDock : public TriggerAction
{
public:
	Act_LockDock(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> object;						// "Player" / "Everyone"
	TString<48> gate;
	int lock;								// 1: lock, 0: unlock
};

// "Act_LockManeuvers = on": the player's ship's maneuvers.
class Act_LockManeuvers : public TriggerAction
{
public:
	Act_LockManeuvers(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool lock;
};

// "Act_MarkObj = object / label, mark"
class Act_MarkObj : public TriggerAction
{
public:
	Act_MarkObj(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> name;
	int mark;
};

// "Act_MovePlayer = x, y, z, range"
class Act_MovePlayer : public TriggerAction
{
public:
	Act_MovePlayer(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	Vector position;
	float range;							// squared
};

// "Act_NagClamp = on": the nags are quiet.
class Act_NagClamp : public TriggerAction
{
public:
	Act_NagClamp(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool clamp;
	bool unknown0D;							// true
	bool unknown0E;							// true
};

// "Act_NagDistLeaving": a nag while the player is too far from an object or
// a position (MissionDistNag).
class Act_NagDistLeaving : public TriggerAction
{
public:
	Act_NagDistLeaving(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String nag;							// the nag's id (Act_NagOff)
	TString<48> object;						// the ship that nags: a [MsnShip], "none"
	TString<48> target;						// the object to stay near, or "position"
	Vector position;
	bool has_position;
	float distance;							// NAG_DISTANCE; -1: the default
	int failure;							// the ids of the text the mission fails with (1: the default)
	bool in_combat;							// NAG_IN_COMBAT / NAG_ALWAYS
	bool out_of_combat;						// NAG_OUT_OF_COMBAT / NAG_ALWAYS
};

// "Act_NagDistTowards": a nag until the player goes to an object or a
// position (MissionDistNag).
class Act_NagDistTowards : public TriggerAction
{
public:
	Act_NagDistTowards(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String nag;
	TString<48> object;						// the ship that nags, "none"
	TString<48> target;						// "OBJ": the object to go to
	float distance;							// NAG_DISTANCE
	int failure;							// the ids of the text the mission fails with (1: the default)
	Vector position;						// "POS"
	bool in_combat;
	bool out_of_combat;
};

// "Act_NagGreet = nag, object": the ship greets the player when he launches
// near it (MissionGreetNag).
class Act_NagGreet : public TriggerAction
{
public:
	Act_NagGreet(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String nag;
	TString<48> object;						// the ship that greets, "none"
};

// "Act_NagOff = nag"
class Act_NagOff : public TriggerAction
{
public:
	Act_NagOff(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String nag;
};

// "Act_NNIds = ids, OBJECTIVE / HISTORY / OBJECTIVE_HISTORY"
class Act_NNIds : public TriggerAction
{
public:
	Act_NNIds(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int ids;						// the text (FmtStr::begin_mad_lib)
	MissionMessageType type;			// OBJECTIVE, HISTORY, OBJECTIVE_HISTORY
};

// "Act_NNPath": the mission's nav path (MissionNavPath).
class Act_NNPath : public TriggerAction
{
public:
	Act_NNPath(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	Vector position;						// the path's end: a position, or the object's
	TString<48> object;						// the object at the end
	unsigned int system;
	int path_ids;							// the text of the objectives on the way (MissionNavPath::path_ids)
	int arrival_ids;						// the text of the last objective (MissionNavPath::arrival_ids)
};

// "Act_PilotParams = ship, no_flee / normal_flee"
class Act_PilotParams : public TriggerAction
{
public:
	Act_PilotParams(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	int mode;								// MissionBase::set_pilot_params: no_flee 0, normal_flee 1
	TString<48> ship;
};

// "Act_PlayerCanDock = on [, exception ...]"
class Act_PlayerCanDock : public TriggerAction
{
public:
	Act_PlayerCanDock(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool can_dock;
	std::vector<unsigned int> exceptions;	// the objects the player may dock with all the same
};

// "Act_PlayerCanTradelane = on [, ring, ring ...]"
class Act_PlayerCanTradelane : public TriggerAction
{
public:
	Act_PlayerCanTradelane(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool can_tl;
	std::vector<TradeLaneException> exceptions;	// the rings the player may use all the same
};

// "Act_PlayerEnemyClamp = min, max" (pub::AI::set_player_enemy_clamp)
class Act_PlayerEnemyClamp : public TriggerAction
{
public:
	Act_PlayerEnemyClamp(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	int min_enemies;						// TargetManager::set_player_enemy_clamp's min: pilots prefer a player with fewer attackers
	int max_enemies;						// its max: a player with more attackers is dropped as a target
};

// "Act_PlayerForm = ship, formation": an NPC ship forms with the player.
class Act_PlayerForm : public TriggerAction
{
public:
	Act_PlayerForm(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> ship;
	Formation* formation;
};

// "Act_PlayMusic = space, danger, battle, override, cross fade, play once"
// (no values or "no_params": pub::Audio::CancelMusic)
class Act_PlayMusic : public TriggerAction
{
public:
	Act_PlayMusic(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	pub::Audio::Tryptich music;
	bool cancel;
};

// "Act_PlayNN = message"
class Act_PlayNN : public TriggerAction
{
public:
	Act_PlayNN(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int message;
};

// "Act_PlaySoundEffect = sound"
class Act_PlaySoundEffect : public TriggerAction
{
public:
	Act_PlaySoundEffect(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int sound;
};

// "Act_PobjIdle"
class Act_PobjIdle : public TriggerAction
{
public:
	Act_PobjIdle(MissionBase* mission);

	void read(INI_Reader& ini) override
	{
	}

	bool execute() override;
};

// "Act_PopUpDialog = title, message, YES_NO / YES_NO_LATER / CLOSE"
class Act_PopUpDialog : public TriggerAction
{
public:
	Act_PopUpDialog(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int title;						// ids
	unsigned int message;					// ids
	unsigned int buttons;					// YES_NO 3, YES_NO_LATER 7, CLOSE 8
};

// "Act_RandomPop = on" (SetRandomPop)
class Act_RandomPop : public TriggerAction
{
public:
	Act_RandomPop(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool on;
};

// "Act_RandomPopSphere = x, y, z, radius, on / off": a sphere without random
// population (AddEncounterZone / RemoveEncounterZone).
class Act_RandomPopSphere : public TriggerAction
{
public:
	Act_RandomPopSphere(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	Vector center;
	float radius;
	int state;								// "on" 0, "off" 1
};

// "Act_RelocateForm = ship, x, y, z [, orientation (quaternion)]": the
// formation of a [MsnShip] (its leader).
class Act_RelocateForm : public TriggerAction
{
public:
	Act_RelocateForm(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> ship;
	Transform transform;
};

// "Act_RelocateShip = ship, x, y, z [, orientation (quaternion)]"
class Act_RelocateShip : public TriggerAction
{
public:
	Act_RelocateShip(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> ship;
	Transform transform;
};

// "Act_RemoveAmbient = script": an "ambi_scene" of the mission
// (MissionAmbiScene::script).
class Act_RemoveAmbient : public TriggerAction
{
public:
	Act_RemoveAmbient(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<128> script;
};

// "Act_RemoveCargo = loot [, count]": the good of a [MsnLoot]'s archetype.
class Act_RemoveCargo : public TriggerAction
{
public:
	Act_RemoveCargo(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> cargo;
	unsigned int count;						// 1
};

// "Act_RemoveRTC = file" (MissionBase::end_rtc)
class Act_RemoveRTC : public TriggerAction
{
public:
	Act_RemoveRTC(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<128> rtc;
};

// "Act_RepChangeRequest": the system and the reputation groups the mission
// copies into MissionBase::rep_request.
class Act_RepChangeRequest : public TriggerAction
{
public:
	Act_RepChangeRequest(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	MissionRepChangeRequest request;
};

// "Act_RevertCam"
class Act_RevertCam : public TriggerAction
{
public:
	Act_RevertCam(MissionBase* mission);

	void read(INI_Reader& ini) override
	{
	}

	bool execute() override;
};

// "Act_RpopAttClamp = on"
class Act_RpopAttClamp : public TriggerAction
{
public:
	Act_RpopAttClamp(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool on;
};

// "Act_RpopTLAttacksEnabled = on" (SetTradelaneAttacks)
class Act_RpopTLAttacksEnabled : public TriggerAction
{
public:
	Act_RpopTLAttacksEnabled(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool on;
};

// "Act_Save = save point [, text]": the game is saved (pub::Save) with a
// mission message.
class Act_Save : public TriggerAction
{
public:
	Act_Save(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String save;							// MissionBase::save_trigger
	unsigned int text;						// pub::Save's second argument; 1
};

// "Act_SendComm = sender, receiver, line [, delay [, voice [, ?, head, body,
// accessories ...]]]"
class Act_SendComm : public TriggerAction
{
public:
	Act_SendComm(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> sender;
	TString<48> receiver;					// "anyone", "Player"
	unsigned int line;						// pub::GetNicknameId
	Costume costume;						// the sender's (head 0: none)
	unsigned int voice;						// pub::GetVoiceID
	unsigned int name;						// the ids of the sender's name shown with the line (pub::SpaceObj::SendComm's name)
	int delay;								// seconds, 1 - 10; -1: the default
};

// "Act_SetFlee = SET_POS / SET_OBJ / CLEAR, ship, (x, y, z | object),
// distance, flag": where an NPC ship flees to.
class Act_SetFlee : public TriggerAction
{
public:
	Act_SetFlee(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> ship;
	int mode;								// SET_POS 0, SET_OBJ 1, CLEAR 2
	Vector position;
	TString<48> object;
	float distance;
	bool dock;								// the ship docks at the object instead of flying to it
};

// "Act_SetInitialPlayerPos = x, y, z, orientation (quaternion)"
class Act_SetInitialPlayerPos : public TriggerAction
{
public:
	Act_SetInitialPlayerPos(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	Transform transform;
};

// "Act_SetLifeTime = ship / label, time": the despawn time of an NPC ship (or
// of the mission's ships of a label).
class Act_SetLifeTime : public TriggerAction
{
public:
	Act_SetLifeTime(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> ship;
	float lifetime;							// 1
};

// "Act_SetNNHidden = objective / all, hidden"
class Act_SetNNHidden : public TriggerAction
{
public:
	Act_SetNNHidden(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	bool show;								// not hidden
	ID_String objective;
};

// "Act_SetNNObj = objective [, HISTORY / OBJECTIVE / OBJECTIVE_HISTORY]"
class Act_SetNNObj : public TriggerAction
{
public:
	Act_SetNNObj(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String objective;
	int state;								// 0x3A; HISTORY 0x12A, OBJECTIVE 0x11A, OBJECTIVE_HISTORY 0x13A
};

// "Act_SetNNState = objective, ACTIVE / INACTIVE / COMPLETE / FAILED"
class Act_SetNNState : public TriggerAction
{
public:
	Act_SetNNState(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String objective;
	int state;								// ACTIVE 1, FAILED 2, COMPLETE 3, INACTIVE 4
};

// "Act_SetOffer = text": the mission's offer text (Mission::mission_offer).
class Act_SetOffer : public TriggerAction
{
public:
	Act_SetOffer(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int text;
};

// "Act_SetOrient = object, w, x, y, z": the orientation of the player's ship.
class Act_SetOrient : public TriggerAction
{
public:
	Act_SetOrient(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> object;
	Quaternion orientation;
};

// "Act_SetPriority = label, ALWAYS_EXECUTE / NORMAL"
class Act_SetPriority : public TriggerAction
{
public:
	Act_SetPriority(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String label;
	int priority;							// pub::AI::DirectivePriority
};

// "Act_SetRep = object / Player, faction, value (a number or a REP_* name)"
class Act_SetRep : public TriggerAction
{
public:
	Act_SetRep(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> object;
	TString<48> faction_name;
	unsigned int faction;
	float value;
};

// "Act_SetShipAndLoadout = ship / none, loadout / none": the player's ship.
class Act_SetShipAndLoadout : public TriggerAction
{
public:
	Act_SetShipAndLoadout(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<32> loadout_name;
	TString<32> ship_name;
	EquipDescVector loadout;				// Common's (pub::Player::SetShipAndLoadout)
	unsigned int ship;						// the archetype
};

// "Act_SetTitle = text": the mission's title (Mission::mission_title).
class Act_SetTitle : public TriggerAction
{
public:
	Act_SetTitle(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int text;
};

// "Act_SetVibe = object, object, min [, max]" (numbers or REP_* names):
// MissionBase::set_vibe.
class Act_SetVibe : public TriggerAction
{
public:
	Act_SetVibe(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> object1;
	TString<48> object2;
	float min;
	float max;								// min if not given
};

// "Act_SetVibeLbl = label, label, min [, max]": between the mission's ships /
// solars of two labels.
class Act_SetVibeLbl : public TriggerAction
{
public:
	Act_SetVibeLbl(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String label1;
	ID_String label2;
	float min;
	float max;
};

// "Act_SetVibeLblToShip = label, object, min [, max]": the objects of a label
// towards an object.
class Act_SetVibeLblToShip : public TriggerAction
{
public:
	Act_SetVibeLblToShip(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String label;
	TString<48> object;
	float min;
	float max;
};

// "Act_SetVibeOfferBaseHack = base": the base's faction likes the player.
class Act_SetVibeOfferBaseHack : public TriggerAction
{
public:
	Act_SetVibeOfferBaseHack(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	unsigned int base;
};

// "Act_SetVibeShipToLbl = object, label, min [, max]": an object towards the
// objects of a label.
class Act_SetVibeShipToLbl : public TriggerAction
{
public:
	Act_SetVibeShipToLbl(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> object;
	ID_String label;
	float min;
	float max;
};

// "Act_SpawnFormation = formation [, x, y, z [, orientation (quaternion)]]": a
// [MsnFormation] of the mission.
class Act_SpawnFormation : public TriggerAction
{
public:
	Act_SpawnFormation(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> name;
	Transform transform;
	bool has_position;
	bool has_orientation;
};

// "Act_SpawnLoot = loot [, x, y, z [, orientation (quaternion)]]": a
// [MsnLoot] of the mission.
class Act_SpawnLoot : public TriggerAction
{
public:
	Act_SpawnLoot(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> name;
	Transform transform;
	bool has_position;
	bool has_orientation;
};

// "Act_SpawnShip = ship [, objectives [, x, y, z [, orientation
// (quaternion)]]]": a [MsnShip] of the mission.
class Act_SpawnShip : public TriggerAction
{
public:
	Act_SpawnShip(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> name;
	TString<48> ship_name;					// the name the ship gets
	Transform transform;
	bool has_position;
	bool has_orientation;
	bool has_name;
	ID_String objectives;					// "no_ol": none
};

// "Act_SpawnShipRel = ship, objectives, object, DIRECTIONAL / POINT /
// RELATIVE, x, y, z [, angle [, name]]"
class Act_SpawnShipRel : public TriggerAction
{
public:
	Act_SpawnShipRel(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> name;						// the ship, or its wing
	TString<48> rel_object;
	TString<48> ship_name;
	Transform transform;					// the offset: its translation
	int mode;								// POINT 0, DIRECTIONAL 1, RELATIVE 2
	bool unknownDC;
	bool has_name;
	ID_String objectives;
	float angle;							// the turn about the up axis in degrees (PlaceRelative); -1: none
};

// "Act_SpawnSolar = solar [, x, y, z [, orientation (quaternion)]]": a
// [MsnSolar] of the mission.
class Act_SpawnSolar : public TriggerAction
{
public:
	Act_SpawnSolar(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	TString<48> name;
	Transform transform;
	bool has_position;
	bool has_orientation;
};

// "Act_StartDialog = dialog [, repeat]" (StartDialog)
class Act_StartDialog : public TriggerAction
{
public:
	Act_StartDialog(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	ID_String dialog;
	int repeat;								// -1; 1 .. 10: the dialog starts again after that many seconds
	bool waiting;							// the next execute sets the timer instead of starting the dialog
};

// "Act_StaticCam = x, y, z, orientation (quaternion)": the player's camera is
// held (MissionBase::hold_player).
class Act_StaticCam : public TriggerAction
{
public:
	Act_StaticCam(MissionBase* mission);

	void read(INI_Reader& ini) override;
	bool execute() override;

	Transform transform;
	float unknown3C;						// pub::Player::SetCamera's third argument
	float unknown40;						// its fourth
};

// ---- The nags -----------------------------------------------------------

// The default distance of a nag.
const float NAG_DISTANCE = 4000.0f;

// The greeting of an NPC ship (Act_NagGreet): when the player's ship
// launches near it, the ship greets the player.
class MissionGreetNag : public MissionBaseObject
{
public:
	MissionGreetNag()
	{
		events.push_back(CONTROLLER_MSG_LAUNCH_COMPLETE);
	}

	bool handle_event(int event, const void* data) override;
};

// A nag that the player is too far from an object or a position
// (Act_NagDistLeaving / Act_NagDistTowards). While the player is farther away
// than 'distance', a timer runs (20 s); when it expires and the player has
// not come nearer by 'approach', the object (or the Neural Net) nags; the
// fourth nag fails the mission with the text 'failure'.
class MissionDistNag : public MissionBaseObject
{
public:
	MissionDistNag();

	bool handle_event(int event, const void* data) override;
	void say(const char* line) override;

	// False: that was the last one.
	virtual bool count_nag();

	MissionBase* mission;
	unsigned int target;					// the object to stay near / go to; 0: the position
	float distance;							// 2000
	int failure;							// the ids of the text the mission fails with (MissionBase::set_result)
	Vector position;						// the target's
	Vector last;							// the player's position when the timer was set
	float approach;							// 900: how much nearer the player must come while the timer runs
	bool has_position;
	bool in_combat;							// the target ship nags while it fights ("nag_dst_ship")
	bool out_of_combat;						// ... while it does not ("nag_pos")
	bool at_position;						// Act_NagDistLeaving ("nag_leaving_mission_area")
	unsigned int timer;						// the id of the running timer
	bool timing;							// the timer runs
	int count;								// the nags left: 4
};

// ---- Helpers ------------------------------------------------------------

// The transform of a ship placed relative to 'object' (Act_SpawnShipRel):
// mode 0 - 2500 m from the object on the line from the offset's position to
// it, 1 - at the object's position plus the offset's, 2 - the offset's
// position turned with the object; the orientation is the object's, turned
// by 'angle' degrees about the up axis when it is not negative.
void PlaceRelative(const int& mode, const unsigned int& object, const Transform& offset, float angle,
	Transform& result);

// An attitude of an INI line's value 'index': a number (IsNumber), or a
// REP_* name (MissionBase::get_rep_value).
float ReadRepValue(INI_Reader& ini, unsigned int index, MissionBase* mission);

#endif // MISSIONSCRIPT_H
