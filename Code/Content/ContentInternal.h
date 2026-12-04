#pragma once

#ifndef CONTENTINTERNAL_H
#define CONTENTINTERNAL_H

#include <stdio.h>

#include <list>
#include <map>
#include <string>
#include <utility>
#include <vector>

#include <Common/CommReferrable.h>
#include <Common/Costume.h>
#include <Common/FmtStr.h>
#include <Common/ID_String.h>
#include <Common/IMessageRouter.h>
#include <Common/SMControllerEvent.h>
#include <Common/SMEventData.h>
#include <Common/SMMessage.h>
#include <Common/StateMachine.h>
#include <Common/StateMachineMessage.h>
#include <Common/TString.h>
#include <Common/weighted_vector.h>
#include <Server/pub.h>
#include <x86math/3dMath.h>

#include "ContentBase.h"
#include "NpcClasses.h"

/*
 * ContentInternal.h
 *
 * What one object of Content.dll uses of another, above the NPC classes:
 * the free functions every object may call (data files, game time, the
 * players, the systems, the docks and gates, the switches of the mission
 * scripts), the content message router, and the records of the data files
 * several objects read (formations, random encounters, loot, factions, voices,
 * killable solars, scenes and dialogs). Each function is defined by the
 * object named in content-headers.md.
 *
 * The mission classes (MissionClasses.h), the players (PlayerClasses.h), the
 * mission bases (MissionBases.h) and the comm lines (GcsClasses.h) build on
 * this header.
 */

class INI_Reader;
class MessageHandler;
class ObjectiveList;
class RandomEncounterParams;
class RandomEncounterPzr;
struct DockReservation;
struct MissionCreateInfo;

// ---- Data files and messages --------------------------------------------

// Opens 'file' below the game's data path; what INI_Reader::open returns.
bool OpenDataIni(const char* file, INI_Reader& ini);

// pub::Controller::_SendMessage for the content's own messages (0x1000 -
// 0x1011).
int SendContentMessage(const unsigned int& controller, int msg, const void* data);

// The content's own messages (SendContentMessage). The objects of the content
// tell each other with them what their NPCs and players do; the data that
// goes with each is named in its comment.
enum ContentMessage
{
	CONTENT_MSG_MISSION_START = 0x1000,			// Story starts the mission it created (no data)
	CONTENT_MSG_COMBAT_STATE = 0x1001,			// CombatStateMessage: 0 engage, 1 / 2 no engagement (the reason), 3 / 4 all clear
	CONTENT_MSG_COMBAT_DRIFT = 0x1002,			// ShipSystemMessage
	CONTENT_MSG_HELP = 0x1003,					// ShipObjectMessage: 'ship' turned hostile to an enemy of 'object' (its help)
	CONTENT_MSG_FLEE = 0x1004,					// ShipObjectMessage: 'object' is the reason
	CONTENT_MSG_FRIENDLY_FIRE = 0x1005,			// AngerMessage
	CONTENT_MSG_SHIP_TARGET = 0x1006,			// ShipTargetMessage: an NPC's directive target
	CONTENT_MSG_JUMPGATE_ACTIVATED = 0x1007,	// unsigned int: the gate that opened
	CONTENT_MSG_SHIP_LEAD = 0x1008,				// ShipLeadMessage
	CONTENT_MSG_NEW_LEADER = 0x1009,			// NpcShip*[2]: the new leader of a group, the old one
	CONTENT_MSG_NPC_SYSTEM_EXIT = 0x100A,		// ShipSystemMessage: an NPC left the system
	CONTENT_MSG_MISSION_STARTED = 0x100B,		// ControllerArgs: a mission of the player starts (MPlayer)
	CONTENT_MSG_ENCOUNTER_LAUNCHED = 0x100C,	// std::list<unsigned int>: the wings an encounter launched
	CONTENT_MSG_RUMOR_HEARD = 0x100D,			// RumorHeardMessage
	CONTENT_MSG_INSIGHTS = 0x100E,				// ShipObjectMessage
	CONTENT_MSG_SHIP_SYSTEM_ENTER = 0x100F,		// ShipSystemEnterEvent: a trigger event of the story missions, never sent
	CONTENT_MSG_NPC_CREATED = 0x1010,			// ObjDistance*: an NPC ship was made
	CONTENT_MSG_SHIP_TETHER = 0x1011,			// ShipTetherMessage
};

// CONTENT_MSG_COMBAT_DRIFT, CONTENT_MSG_NPC_SYSTEM_EXIT.
struct ShipSystemMessage
{
	unsigned int ship;
	unsigned int system;
};

// CONTENT_MSG_HELP, CONTENT_MSG_FLEE, CONTENT_MSG_INSIGHTS.
struct ShipObjectMessage
{
	unsigned int ship;
	unsigned int object;
	unsigned int system;
};

// CONTENT_MSG_FRIENDLY_FIRE: a player's ship hit (1) or killed an object
// that was not hostile.
struct AngerMessage
{
	int hostile;
	unsigned int playerShip;
	unsigned int object;
	unsigned int system;
};

// CONTENT_MSG_SHIP_TARGET.
struct ShipTargetMessage
{
	unsigned int ship;
	unsigned int unknown04;
	unsigned int target;
};

// CONTENT_MSG_SHIP_LEAD: how a ship leading another one gets on (its lead
// status and position).
struct ShipLeadMessage
{
	unsigned int ship;
	unsigned int object;
	int status;
	float distance;	// the distance lead_object_event reported
	Vector position;
};

// CONTENT_MSG_SHIP_TETHER: a ship's tether to another one held or broke.
struct ShipTetherMessage
{
	unsigned int ship;
	unsigned int object;
	unsigned int unknown08;
	bool broken;
};

// CONTENT_MSG_RUMOR_HEARD: a player heard the rumor of the character
// standing at a fixture.
struct RumorHeardMessage
{
	unsigned int client;
	TString<32> fixture;
};

// The global data files of the content objects: read when GameSupport is
// created, freed when it goes.
void LoadContentData();
void ClearContentData();

// The module handle of Content.dll (DllMain).
extern HINSTANCE__* g_content_module;

// ---- The content message router -----------------------------------------

// The router of the content objects' state machine messages (one instance,
// made and deleted by GameSupport; g_message_router points to it while it
// lives). A message sent with a delay is cloned and kept, by delivery time,
// until SpaceSupport's timer for the router (timer_id) expires; one without
// is delivered at once to the handler of its receiver.
class TimerMessageRouter : public IMessageRouter
{
public:
	TimerMessageRouter();
	virtual ~TimerMessageRouter();

	void send_message(StateMachineMessage* message, float delay, unsigned int receiver, unsigned int sender,
		int state) override;
	unsigned int register_handler(MessageHandler* handler) override;
	void unregister_handler(MessageHandler* handler) override;
	MessageHandler* find_handler(unsigned int id) override;

	// SpaceSupport's timer message: delivers the first waiting message if
	// the timer is the router's.
	virtual void timer_expired(const pub::Controller::TimerExpired& timer);

	std::list<StateMachineMessage*> messages;	// the delayed copies, by delivery time
	unsigned int timer_id;						// NextTimerId
	unsigned int last_handler;					// the id given to the last registered handler
	std::list<MessageHandler*> handlers;
};

extern IMessageRouter* g_message_router;

// ---- State machine events -------------------------------------------------

// Entering / leaving a state.
inline bool IsEnterEvent(const SMEventData* event)
{
	return event->is_sm_event() && event->get_event_type() == SM_EVENT_ENTER;
}

inline bool IsExitEvent(const SMEventData* event)
{
	return event->is_sm_event() && event->get_event_type() == SM_EVENT_EXIT;
}

// The message an event carries if it is for 'state' (its delivery state is
// SM_ANY_STATE or 'state'), else null.
inline const StateMachineMessage* GetStateMessage(const SMEventData* event, int state)
{
	if (event->get_event_type() != SM_EVENT_MESSAGE)
	{
		return nullptr;
	}
	const StateMachineMessage* message = static_cast<const SMMessage*>(event)->message;
	const int delivery = message->get_delivery_state();
	return delivery == SM_ANY_STATE || delivery == state ? message : nullptr;
}

// ... if it is of a type.
inline const StateMachineMessage* GetStateMessage(const SMEventData* event, int state, unsigned int type)
{
	const StateMachineMessage* message = GetStateMessage(event, state);
	return message != nullptr && message->get_message_type() == type ? message : nullptr;
}

// The data of a controller message event, or null for another event.
inline const void* GetControllerData(const SMEventData* event, int message)
{
	if (event->get_event_type() != SM_EVENT_USER)
	{
		return nullptr;
	}
	const SMControllerEvent* controller = static_cast<const SMControllerEvent*>(event);
	return controller->event == message ? controller->data : nullptr;
}

// The controller id of the SpaceSupport object (messages and timers of the
// space objects go to it).
extern unsigned int g_space_support_id;

// The controller id of the SpacePop object (an NPC ship whose controller it
// is belongs to the random population).
extern unsigned int g_space_pop_controller;

// ---- Game time ----------------------------------------------------------

// The game time (the sum of the frame times GameSupport is given).
double GetGameTime();

// |a - b|, or -1 when one of them is -1 (not set).
double GetTimeDifference(const double& a, const double& b);

// A new number of the content's serial counter (group ids ...).
unsigned int NextSerialNumber();

// "Not set" for a time stored as a float.
const float NO_TIME = -1.0f;

// ---- Mission bases (MissionBases.h; FindBaseInfo: NpcClasses.h) ----------

// One BaseInfo per base of the universe (missions\mBases.ini), then the
// [DynBaseInfo] sections of the reader it is handed; freed again. The save
// writes nothing.
void LoadBaseInfos(INI_Reader& ini);
void ClearBaseInfos();
void SaveBaseInfos(FILE* file);

// The NewsItem sections of missions\news.ini (they replace those of an
// earlier load).
void LoadNews(INI_Reader& ini);

// The indices of the character placements of a room an NPC may stand at
// (placement names zg\npc\m...\a).
void GetNpcPlacements(unsigned int location, std::vector<int>& placements);

// The generic scripts of the base characters (the GenericScripts sections
// of a file) and the scripts a voice must not say (GCS_Exclusions sections;
// LoadGcsExclusions replaces those of an earlier load).
void LoadGenericScripts(const char* file);
void ClearGenericScripts();
void LoadGcsExclusions(const char* file);

// ---- Story states -------------------------------------------------------

// The last story state ("mission_end"): the story is complete.
const int STORY_STATE_END = 42;

// The names of the story states 0 .. 42 ("base_0_rank", "mission_01a_load"
// ... "mission_end"); the last entry is empty. Looked up with
// FindNamedValue. As shipped: an unknown name leaves the caller's state as it
// was.
extern NamedValue g_story_state_names[43];

// ---- Systems ------------------------------------------------------------

// The information about a star system (0 if it is not known), and all of
// them.
SystemInfo* GetSystemInfo(const unsigned int& system);
std::map<unsigned int, SystemInfo>& GetSystemInfos();
void ClearSystemInfos();

// A new game or a saved one: the systems again, then the [DynSysInfo]
// sections of the save (only their nickname is looked at). The save writes
// nothing.
void LoadSystemData(INI_Reader& ini);
void SaveSystemData(FILE* file);

// The waypoints from 'from' to 'to' in the system (trade lanes where they
// save time; false: no way).
bool PlanWaypoints(SystemInfo* system, const Vector& from, const Vector& to, std::list<GuideWaypoint>& waypoints,
	int max, const float& radius, bool);

// The same for a player's navigation map (a straight line if there is no
// way).
bool FindPlayerPath(unsigned int client, SystemInfo* system, const Vector& from, const Vector& to,
	std::list<GuideWaypoint>& path, int max, const float& radius, bool);

// The squared distance of a point from the segment start - end; 'nearest' is
// the segment's point nearest to it.
float GetSegmentDistance(const Vector& point, const Vector& start, const Vector& end, Vector& nearest);

// The squared distance of two objects / of an object and a place (-1 if a
// location is not known).
float GetDistanceSquared(const unsigned int& a, const unsigned int& b);
float GetDistanceSquared(const unsigned int& object, Vector position);

// A random place at 'distance' from 'origin' within 'angle' of its heading.
void GetRandomPlacement(const Transform& origin, const float& angle, const float& distance, Transform& placement);

// Whether a text starts like a number (a digit or '-').
bool IsNumber(const char* text);

// The shortest paths between the star systems (Universe\
// systems_shortest_path.ini, shortest_legal_path.ini,
// shortest_illegal_path.ini). 'type' is the ConnectionType: 0 any connection,
// 1 the jump gates, 2 the jump holes.
typedef std::list<unsigned int> SystemPath;	// the systems from the start to the end, both included

// Reads the tables, or computes and writes them if the data has none.
void InitSystemPaths();

// The jump gate / hole out of 'from' on the path to 'to' (0 if there is
// none).
unsigned int GetNextJump(unsigned int from, unsigned int to, int type);

// The path from 'from' to 'to' (empty if there is none).
SystemPath GetSystemPath(unsigned int from, unsigned int to, int type);

// The position of the jump gate / hole 'jump' of 'system' and the system it
// leads to (0, or -2 if 'system' has no such connection).
int GetJumpPosition(unsigned int system, unsigned int jump, Vector& position);
int GetJumpDestination(unsigned int system, unsigned int jump, unsigned int& destination);

// ---- The random population (SpacePop) -------------------------------------

// The spheres no new ship starts in, each in its system (0: in every system -
// a mission script's "random pop sphere" names none; a random mission's
// battle has its system): an equal one is not added twice.
void AddEncounterZone(unsigned int system, Vector position, float radius);
void RemoveEncounterZone(unsigned int system, Vector position, float radius);
void ClearEncounterZones();

// The switches of the mission scripts.
bool GetHostileClamp();
void SetHostileClamp(bool on);
bool GetRandomPop();
void SetRandomPop(bool on);
bool GetTradelaneAttacks();
void SetTradelaneAttacks(bool on);

// The zones of the system at a place: those it is in (one of them picked by
// its radius, the others listed), the "population_additive" ones within
// 2000 m and those ahead in its view within 4000 m; 'empty' when one of the
// first has no density.
void GetZonesAt(SystemInfo* system, const Transform& place, std::vector<SystemZone*>& zones,
	std::vector<SystemZone*>& fields, std::vector<SystemZone*>& others, bool& empty);

// Whether new ships keep clear of the solars of the system (always in
// multiplayer; in single player the systems' "rpop_solar_detection").
bool GetRpopSolarDetection();
void SetRpopSolarDetection(bool detect);

// The density check's near range in multiplayer, and the distance at which a
// ship counts as arrived at its dock.
extern float g_density_range_mp;
extern float g_dock_arrival_range;

// The chance ZonePopulation last spawned with (-0.01: none).
extern float g_spawn_chance;

// The mission script's attitude and scan clamps.
extern bool g_att_clamp;
extern bool g_scan_clamp;

// The "debug" value of the story's save data.
extern bool g_story_debug;

// ---- Docks and gates (DockDenial) -----------------------------------------

// Whether the faction of the reputation 'rep' has an entry at the base.
bool BaseHasFaction(const int& rep, const unsigned int& base);

// Whether 'object' is docked at a base where the faction is.
bool IsDockedAtFactionBase(const unsigned int& faction, const unsigned int& object);

// Whether the object is locked for the NPCs.
bool IsDockDenied(const unsigned int& object);

// The jump gates / holes locked for a client (ALL_OBJECTS: for every player),
// whether 'player' (ALL_OBJECTS: anyone) may not use 'gate', and the locks.
void GetLockedGates(const unsigned int& client, VectorSet<unsigned int>& gates);
bool IsGateLocked(const unsigned int& player, const unsigned int& gate);
void LockGate(const unsigned int& client, const unsigned int& gate);
void UnlockGate(const unsigned int& client, const unsigned int& gate);
void LockGateForNpcs(const unsigned int& gate);
void UnlockGateForNpcs(const unsigned int& gate);

// The [locked_gates] section of the save game.
void SaveLockedGates(FILE* file);
void LoadLockedGates(INI_Reader& ini);

// A free docking point of 'target' for a ship of the classes (nearest to
// 'position' if it is given).
int PickDockPoint(VectorSet<unsigned int>& classes, const unsigned int& target, const Vector* position, int& index);

// The bay's animation is to be played (UpdateDockActivations); an opening
// wins over a closing.
void SetDockActivation(unsigned int object, int index, bool active);
void UpdateDockActivations();

// Drops the reservations that are too old and docks the ships that waited.
void UpdateDockReservations();

// A reservation goes (the bay closes unless ships are queued for creation
// there; 'it' moves on) and the ships waiting are asked again.
void ReleaseDockReservation(std::list<DockReservation>::iterator& it);

// The entry of a ship in one of the docking lists (end() if it has none).
std::list<DockReservation>::iterator FindDockEntry(std::list<DockReservation>& list, unsigned int ship);

// The ship no longer docks: it leaves the queue (its lights go off) and its
// reservations go; 'group': those of its wing as well.
void CancelDock(unsigned int ship, unsigned int target, bool group);

// The wing of a ship that docks with a jump gate / hole or a trade lane ring
// follows it at once (the NPC ships take the leader's directives and
// behaviour); 'players' / 'wait': what the players' ships of the group do.
void DockFollowers(const unsigned int& system, const unsigned int& ship, bool wait, bool players);

// A wing member follows its leader through the jump gate / hole or trade
// lane ring the leader docks with, or no longer does.
void FollowLeaderDock(NpcDirectives* ship);
void CancelLeaderDock(NpcDirectives* ship, int leader);

// Switches the lights of a ship ('group': of its wing) on or off.
void SetShipLights(unsigned int ship, bool on, bool group, SystemInfo* system);

// ---- Ships and groups (SpaceSupport) --------------------------------------

// The leader of a group: an NPC ship or a player's ship.
NpcDirectives* FindGroupLeader(int leader);

// Moves a ship and drops its dock reservations.
void RelocateShip(const unsigned int& ship, const unsigned int& system, const Vector& position, const Matrix& orientation);

// The attitude of ship1 towards ship2 ('group': between their groups;
// 'mutual': both ways). IsInGroup: whether 'ship' is the NPC or one of its
// group.
void SetShipAttitude(SystemInfo* system, unsigned int ship1, unsigned int ship2, bool group, bool mutual,
	float attitude);
bool IsInGroup(NpcDirectives* npc, unsigned int ship);

// A random attitude in [min, max] of ship1 towards ship2 (returned; -2 if a
// reputation is not known), the attitude of ship1 towards ship2, and whether
// an object is a solar that is not a waypoint (the system is not used).
float SetRandomAttitude(unsigned int ship1, unsigned int ship2, float min, float max);
bool GetShipAttitude(unsigned int ship1, unsigned int ship2, float& attitude);
bool IsSolar(unsigned int object, SystemInfo* system);

// A comm of an NPC: pub::SpaceObj::SendComm of the lines with the voice,
// costume and name (the system is not used).
int SendNpcComm(SystemInfo* system, unsigned int sender, unsigned int receiver, unsigned int* lines, const int& count,
	unsigned int voice, unsigned int name, const Costume* costume, unsigned int text, float delay, bool flag);

// The length of a voice line in seconds (-1 if it is not known), and the
// [Voice] / [Sound] sections of a voices file (the size of the table).
float GetVoiceLineLength(const unsigned int& voice, const unsigned int& line);
int LoadVoiceLineLengths(INI_Reader& ini);

// ---- NPC data -----------------------------------------------------------

// The [<Block>] / [Pilot] sections of a pilots file, and all of them freed.
bool LoadPilots(INI_Reader& ini);
void ClearPilots();

// The ship classes (missions\shipclasses.ini [ShipClass]) and the mission
// properties of each [Ship] of ships\shiparch.ini.
void LoadShipClasses(INI_Reader& ini);
void ClearShipClasses();
void LoadShipProperties(INI_Reader& ini);

// The ship class whose members are 'archs'.
bool PickShipClass(ID_String& ship_class, const std::vector<unsigned int>& archs);

// Despawn times of an NPC ship (NpcShipInfo / NpcShip::despawn_time):
// NPC_UNSET never; NPC_IN_WING the time of random encounter and trade lane
// attack ships (RandomEncounterParams, TLParams) and of a ship that joins a
// mission's wing (Mission::add_to_wing); also NpcShipInfo's despawn_timer
// default.
const float NPC_UNSET = -1.0f;
const float NPC_IN_WING = 24.0f;

// ---- Mission board (MissionDifficulty) ------------------------------------

// The mission board's description of a random mission: the parameters the
// mission's controller is created with (a mission creator's create / load
// hand it out, CreateInstance hands it to the mission) and a reference
// counted object the mission keeps. Its values are the [RandomMission]
// section of a save game.
struct RandomMissionInfo : public pub::Controller::CreateParms, public RefCounted
{
	RandomMissionInfo();

	virtual void save(FILE* file);
	virtual void read_value(INI_Reader& ini);

	unsigned int player;					// the mission's player
	unsigned int system;					// "dest_sys": the mission's system
	unsigned int offer_group;				// "offer_group" (-1): the faction offering it
	unsigned int enemy_group;				// -1; DestroyMission's "enemy_group"
	unsigned int offer_base;				// "offer_base"
	int offer_ids;							// "offer_ids"
	FmtStr text;
	int reward;								// "reward"
	float rep_reward;						// "rep_reward"
	float rep_hit;							// "rep_hit"
	float time_limit;						// the seconds the mission's clock runs (360)
	float difficulty;						// "difficulty"
	int jump_pref;							// "jump_pref"
};

// missions\RankDiff.ini ([RankDiffDB]), and freed.
void LoadRankDiffs(INI_Reader& ini);
void ClearRankDiffs();

// A random difficulty in [low, high] for a player's mission (0: none fits).
float GetMissionDifficulty(MPlayer* player, float low, float high);

// -1 too easy for the player's story state, 0 right, 1 too hard.
int CompareMissionDifficulty(MPlayer* player, float difficulty);

// The creator of the missions of a type (only the destroy missions: the type
// is not read).
bool CreateMissionCreator(const char* type, MissionCreateInfo& info);

// A system's objects are loaded for the missions (once), and all released
// again.
void LoadPendingSystem(unsigned int system);
void UnloadPendingSystems();

// ---- What a base NPC offers (RepGroupIni) ---------------------------------

// "bribe = faction, cost, text"
struct BribeRecord
{
	bool read(INI_Reader& ini);

	// Not a friend of the faction yet.
	bool is_available(MPlayer* player) const;

	unsigned int cost;						// more than 0
	unsigned int faction;					// a reputation group
	int text;								// the ids of the offer's text ("bribe" value 2)
};

// "know = text, knowledge, cost, reputation level"
struct KnowRecord
{
	bool operator==(const KnowRecord& other) const
	{
		return memcmp(this, &other, sizeof(KnowRecord)) == 0;
	}

	// False for a level above 3.
	bool read(INI_Reader& ini);
	bool is_available(MPlayer* player, float reputation) const;

	unsigned int cost;
	unsigned int knowledge;
	int text;								// the ids of the knowledge's text ("know" value 0)
	unsigned int level;						// reputation level 0 .. 3
};

// "rumor = first story state, last story state, reputation level, text, ..."
struct RumorRecord
{
	RumorRecord()
	{
		memset(this, 0, sizeof(*this));
	}

	bool read(INI_Reader& ini);

	// The weight of the rumor for the player now (0: not now).
	unsigned int get_weight(MPlayer* player, float reputation) const;

	int min_rank;							// the story states between which it is told
	int max_rank;
	int level;								// reputation level 0 .. 3
	unsigned int texts[8];
};

// ---- Scenes of a base (BaseCharacters) ------------------------------------

struct NpcCharacter;

// A [Char] section: what the scene puts into the room.
struct SceneActor
{
	SceneActor() : npc(nullptr), placement(-1)
	{
	}

	TString<32> fixture;					// "actor"
	const NpcCharacter* npc;				// "actor" / "npc": the NPC of that nickname (g_npc_characters)
	int placement;							// "spot"
	std::string name;						// "fidget": the posture
};

// A line of a [CharacterEncounter] section: greet 0, walkup 1, action 2,
// offer 3, decision 4, accept 5, decline / reject 6.
struct SceneString
{
	SceneString()
	{
	}

	SceneString(int id) : id(id)
	{
	}

	int id;
	TString<64> text;
};

// A scene script of a base: the [CharacterEncounter], [Reserve] and [Char]
// sections of the file a mission script names (BaseInfo::start_scene plays
// it).
struct SceneInfo
{
	SceneInfo();

	// The text of a line (0: none).
	const char* get_string(int id) const;
	bool load(const char* file);

	unsigned int location;					// the room ("Location")
	unsigned int base;						// "Location"
	bool autoplay;							// "autoplay"
	std::vector<SceneActor> actors;			// [Char] sections
	std::vector<int> users;					// the placements of the "spot"s of [Reserve]
	unsigned int text;						// the mad lib of the offer (FmtStr::begin_mad_lib)
	unsigned int nooffer_text;				// "nooffer_text_id"
	unsigned int mission_text;				// "mission_text_id"
	unsigned int relocate_location;			// "relocate_player": a room or the spaceflight location
	unsigned int start_room;				// "start_room"
	unsigned int rtc;						// the number the client reports when the scene ends (IServer::RTCDone; Cnd_RTCDone)
	std::vector<SceneString> strings;		// get_string
};

// ---- Dialogs of the missions (SystemNicknames) ----------------------------

// A line of a [Dialog] section ("line = speaker, listener, voice line").
struct DialogLine
{
	DialogLine()
	{
		unknown69 = false;
		first = false;
		comm.unknown0C = 0.0f;
	}

	TString<48> speaker;
	TString<48> listener;
	bool first;								// no line before it in the section
	bool unknown69;
	ObjDistance::Comm comm;					// id: the voice line before it, voice: its own, receiver: the listener's object
};

// A [Dialog] section of a mission's INI ("nickname", "system", the lines).
struct Dialog
{
	Dialog(unsigned int client) : client(client), system(nullptr)
	{
	}

	// The values behind "nickname".
	void read(INI_Reader& ini);
	bool start(const unsigned int& player);

	unsigned int client;					// the mission's player
	std::map<TString<48>, std::vector<DialogLine>> lines;	// by speaker, in the section's order
	SystemInfo* system;						// "system"
};

// The dialogs by nickname id.
extern std::map<unsigned int, Dialog> g_dialogs;

// Starts the dialog for 'player' (false: no such dialog, or it could not
// start).
bool StartDialog(const unsigned int& dialog, const unsigned int& player);

// A random variant "<line>_<nn><suffix>" of a voice's line into 'variant': 0,
// or -2 (no such voice) / -3 (the voice has no variant of the line);
// 'variant' is cleared then.
int GetLineVariant(const char* line, const char* suffix, unsigned int voice, TString<64>& variant);

// ---- Formations (missions\formations.ini) ---------------------------------

// A position of a formation.
struct FormationPos
{
	FormationPos(const Vector& p, const Matrix& o, bool pl) : pos(p), orient(o), player(pl)
	{
	}

	Vector pos;								// relative to the formation
	Matrix orient;
	bool player;							// "pl_pos"
};

// A [Formation] section: a "nickname" and the positions of the ships ("pos":
// an NPC, "pl_pos": a player).
struct Formation
{
	Formation() : pos(0.0f, 0.0f, 0.0f)
	{
		orient.set_identity();
	}

	int count_player_positions() const;
	int count_npc_positions() const;

	// 0, 0, 0 for a bad index.
	Vector get_position(unsigned int index) const;
	bool get_placement(unsigned int index, Vector& position, Matrix& orientation) const;
	bool is_player_position(unsigned int index) const;

	ID_String id;							// "nickname"
	Vector pos;								// never read from the file: 0, 0, 0
	Matrix orient;							// identity
	std::vector<FormationPos> positions;
};

// The values of one [Formation] section; all freed; a formation by nickname
// id (0: not known).
void ReadFormation(INI_Reader& ini);
void ClearFormations();
Formation* FindFormation(const unsigned int& id);

// ---- Random encounters (RandomEncounterParams) ----------------------------

// The parameters of a random encounter around a player's ship. SPParams and
// TLParams derive from it; their parameterisers (RandomEncounterPzr) read the
// encounter's values into them, handle its events and reset it.
class RandomEncounterParams : public RefCounted
{
public:
	// The place of an encounter relative to the target ship.
	typedef Vector Spawn;

	// A group of ships the encounter may create.
	struct ShipGroup
	{
		ShipGroup() : formation(nullptr), weight(0.0f), min_ships(0), max_ships(0), num_ships(0)
		{
		}

		Formation* formation;				// the formation the ships fly in
		ID_String name;						// the formation's nickname
		float weight;
		int min_ships;
		int max_ships;
		int num_ships;						// the number create_ships makes
		weighted_list<VectorSet<unsigned int>> choices;	// the ship classes of a ship
	};

	RandomEncounterParams();

	// 2 SPParams, 3 TLParams.
	virtual int get_type() = 0;

	// Creates the encounter's ships (the argument is not used here).
	virtual void spawn(bool);

	// Writes "encounter_type = ..." and the values.
	virtual void dump(FILE* file) = 0;

	// The nickname of the next ship create_ships makes: the first of 'names'
	// (taken out of the list) or "rand_enc_ship_%d" with the counter.
	void get_ship_name(TString<48>& name, std::list<TString<48>>* names)
	{
		if (names == nullptr)
		{
			char buffer[64];
			sprintf(buffer, "rand_enc_ship_%d", ship_counter);
			ship_counter++;
			name = buffer;
		}
		else
		{
			name = names->front();
			names->erase(names->begin());
		}
	}

	// 'classes': weighted ship classes, one entry per ship.
	bool create_ships(const Transform& spawn, int count, const DirectiveList& directives,
		const std::list<std::pair<VectorSet<unsigned int>, float>>* classes, std::list<TString<48>>* names,
		pub::AI::DirectivePriority priority, unsigned int flags);

	SystemInfo* system;						// the player's system
	unsigned int client;					// the player's client
	MPlayer* player;
	int faction;							// -1: none
	ID_String pilot;						// "pilot" / "pilot_id" (default "pilot_0")
	std::list<unsigned int> ids;			// handed to every ship it creates
	weighted_list<Spawn> spawns;			// one is picked per encounter by weight
	int ships_created;						// create_ships adds a group's number; spawn clears it
	int encounters;							// the number spawn makes; it clears it when done
	int min_forms;							// "num_forms" 0: the fewest encounters (1 when not set)
	int max_forms;							// "num_forms" 1: the most encounters (3 when not set)
	weighted_list<ShipGroup> groups;		// one is picked per encounter by weight
	TString<48> target_name;				// the parameterisers look its object up
	unsigned int target;
	unsigned int target_ship;				// spawn creates the ships around it
	unsigned int flags;						// handed to create_ships
	float spawn_angle;						// pi / 2
	float spawn_distance;					// 2500
	int empty_radius;						// 7: the radius of the free place a ship needs
	int ship_counter;						// the number of the next "rand_enc_ship_%d"
};

// The parameteriser of a kind of random encounter.
class RandomEncounterPzr : public RefCounted
{
public:
	// The encounter's events: 0x20 the frame (data: the elapsed time, a
	// float), 0x37 reset, TLPzr also 0x16 (a ship enters a trade lane) and
	// 0x3B. True: start the encounter now.
	virtual bool handle_event(RandomEncounterParams* params, int event, void* data) = 0;
	virtual void read(RandomEncounterParams* params, INI_Reader& ini) = 0;
	virtual RandomEncounterParams* reset(RandomEncounterParams* params) = 0;
};

// "SP_Attack": an attack on the player's ship in space, started after a time
// or at a place.
class SPParams : public RandomEncounterParams
{
public:
	SPParams();

	int get_type() override
	{
		return 2;
	}

	void dump(FILE* file) override;

	static const char NAME[];				// "SPParams"

	int activation;							// "activation_type": 1 "location", 2 "time" (0, not read: 2)
	Vector location;						// the place the target ship must come near
	int location_radius;					// the square of the distance, as an int (2500^2)
	float time_max;							// "time": the longest time (300)
	float time_min;							// the shortest time (180)
	float time;								// the time picked between them; 0: pick one
	SystemZone* zone;						// the zone of the target ship when the encounter starts
};

class SPPzr : public RandomEncounterPzr
{
public:
	SPPzr() : elapsed(0.0f)
	{
	}

	bool handle_event(RandomEncounterParams* params, int event, void* data) override;
	void read(RandomEncounterParams* params, INI_Reader& ini) override;
	RandomEncounterParams* reset(RandomEncounterParams* params) override;

	static const char NAME[];				// "SPPzr"

	float elapsed;							// the time since the last start, frame by frame
};

// "TL_Attack": an attack on the player's ship in a trade lane, at the end of
// the lane he flies towards.
class TLParams : public RandomEncounterParams
{
public:
	TLParams();

	int get_type() override
	{
		return 3;
	}

	void spawn(bool now) override;
	void dump(FILE* file) override;

	bool create_ships(const Transform& spawn, int count, const DirectiveList& directives,
		const std::list<VectorSet<unsigned int>>* classes, std::list<TString<48>>* names);

	static const char NAME[];				// "TLParams"

	int attack_chance;						// "tl_attack_chance": percent; +15 for each lane flown through without an attack
	int attack_chance_read_in;				// "tl_attack_chance_read_in": what a reset goes back to
	int direction;							// 1 / -1: the side of the ring the ships come from
	unsigned int ring;						// the ring the player entered the lane at
	unsigned int next_ring;					// the ring he flies to
	unsigned int target_lane;				// "target_tradelane": the ring the attack waits at
	SystemZone* zone;						// the zone of that ring
};

class TLPzr : public RandomEncounterPzr
{
public:
	TLPzr() : spawned(false)
	{
	}

	bool handle_event(RandomEncounterParams* params, int event, void* data) override;
	void read(RandomEncounterParams* params, INI_Reader& ini) override;
	RandomEncounterParams* reset(RandomEncounterParams* params) override;

	static const char NAME[];				// "TLPzr"

	bool spawned;							// the attack waits at its ring
};

// A params object of a type name / type number; a parameteriser of a type
// name.
bool CreateEncounterParams(const char* type, RandomEncounterParams** params);
bool CreateEncounterParams(int type, RandomEncounterParams** params);
bool CreateEncounterPzr(const char* type, RandomEncounterPzr** pzr);

// ---- Factions and NPC ships (CargoGoods) ----------------------------------

// GetAttitude's result: how one regards the other (0.2 or more / between /
// -0.2 or less).
enum
{
	ATTITUDE_FLAG_FRIENDLY = 1,
	ATTITUDE_FLAG_NEUTRAL = 2,
	ATTITUDE_FLAG_HOSTILE = 4,
};

// How 'group' regards 'other'; how the reputation instance 'rep' regards
// 'group'.
int GetAttitude(unsigned int group, unsigned int other);
int GetAttitude(unsigned int group, int rep);

// A faction with its weight (the elements of a zone's population).
typedef std::pair<unsigned int, float> FactionWeight;

// The factions of 'factions' hostile to the reputation 'rep'.
inline void FindHostileFactions(const std::list<FactionWeight>& factions, const int& rep, std::list<FactionWeight>& hostile)
{
	hostile.clear();
	for (std::list<FactionWeight>::const_iterator it = factions.begin(); it != factions.end(); ++it)
	{
		if (GetAttitude(it->first, rep) & ATTITUDE_FLAG_HOSTILE)
		{
			hostile.push_back(*it);
		}
	}
}

// Adds the factions of a zone's population that are in 'factions' to
// 'candidates'.
inline void FindZoneFactions(const weighted_vector<unsigned int>& population, const VectorSet<unsigned int>& factions,
	std::list<FactionWeight>& candidates)
{
	for (const std::pair<unsigned int, float>& entry : population)
	{
		if (factions.contains(entry.first))
		{
			candidates.push_back(entry);
		}
	}
}

// The weighted shares of the factions that are hostile to 'group' and that
// 'group' is hostile to.
void GetHostileShares(const weighted_vector<unsigned int>& factions, const unsigned int& group, float& hostile,
	float& hostile_back);

// The factions (GetFactionGroups) with NPC ships of all the [NPCShipArch]
// nicknames 'ships', with an NPC ship of one of the classes, with an NPC
// ship of all the classes.
void GetFactionsWithShips(const VectorSet<unsigned int>& ships, VectorSet<unsigned int>& factions);
void GetFactionsWithClass(const VectorSet<unsigned int>& classes, VectorSet<unsigned int>& factions);
void GetFactionsWithClasses(VectorSet<unsigned int>& classes, VectorSet<unsigned int>& factions);

// Whether the [NPCShipArch] record has all the classes; whether the faction
// has an NPC ship of one of the classes.
bool HasShipClasses(const VectorSet<unsigned int>& classes, const NpcShipArch* arch);
bool HasShipClass(unsigned int faction, VectorSet<unsigned int>& classes);

// The [NPCShipArch] records of a faction with all of 'classes'; one of them
// at random, of the level or near it.
void GetNpcShipArchs(unsigned int faction, VectorSet<unsigned int>& classes, std::list<const NpcShipArch*>& archs);
const NpcShipArch* PickNpcShipArch(unsigned int faction, VectorSet<unsigned int>& classes, int level);

// A price rounded to its leading digits.
unsigned int RoundPrice(unsigned int price);

// The cargo of a trader. The goods are (good, count) pairs: the counts of the
// cargo a ship of the archetype takes, the faction's goods of a market
// (weighted), the cargo picked for the ship.
void FitCargo(unsigned int ship_arch, weighted_vector<std::pair<unsigned int, unsigned int>>& cargo);
void AddMarketGoods(const std::vector<unsigned int>& goods, const std::vector<std::pair<unsigned int, unsigned int>>& market,
	weighted_vector<std::pair<unsigned int, unsigned int>>& weighted);
void PickCargo(SystemInfo* system, NpcShipInfo& info, weighted_vector<std::pair<unsigned int, unsigned int>>& cargo);

// ---- The players (MPlayer) ----------------------------------------------

// The players by client id.
extern std::map<unsigned int, MPlayer*> g_players;

// The name the mission scripts, the [ObjList] directives and the vibes give
// the player's ship.
inline const TString<48> PLAYER_NICKNAME("Player");

// Two ids compared together.
struct IdPair
{
	bool operator==(const IdPair& other) const;

	unsigned int first;
	unsigned int second;
};

// The player of a client / of a mission (0: none); the single player's.
MPlayer* FindPlayer(const unsigned int& client);
MPlayer* FindPlayerByMission(const unsigned int& mission);
MPlayer* GetFirstPlayer();

// The toughness scale of the players' ships.
void ReadToughnessScale(INI_Reader& ini);

// Whether a player is in the system.
bool HasPlayersInSystem(unsigned int system);

// ---- Loot (LootProps) ---------------------------------------------------

// An [mLootProps] section: the loot of a good ("drop_properties").
struct LootProps
{
	LootProps() : drop_chance(0), min_worth(0), worth_mult(0), min_drop(0), max_drop(0), max_drop_large(0)
	{
	}

	ID_String nickname;
	float drop_chance;						// percent
	int min_worth;
	int worth_mult;
	int min_drop;
	int max_drop;
	int max_drop_large;
};

// A [PhantomLoot] section.
struct PhantomLoot
{
	PhantomLoot() : min_toughness(0), max_toughness(0), chance(0), min_drop(0), max_drop(0)
	{
	}

	ID_String nickname;
	int min_toughness;						// "toughness_range"
	int max_toughness;						// -1: no limit
	float chance;							// "percent_chance"
	int min_drop;							// "num_to_drop"
	int max_drop;
};

// The sections of missions\lootprops.ini, in the file's order.
extern std::vector<LootProps> g_loot_props;
extern std::vector<PhantomLoot> g_phantom_loot;

void ReadLootProps(INI_Reader& ini);
const LootProps* FindDefaultCommodityLoot();		// "default_commodity"
const LootProps* FindDefaultEquipmentLoot();		// "default_equipment"
const LootProps* FindLootProps(const unsigned int& good);
void ReadPhantomLoot(INI_Reader& ini);
void GetPhantomLoot(const int& toughness, std::vector<const PhantomLoot*>& loot);

// ---- Faction tables (RandomMissionText) -----------------------------------

// A set of string resource ids, given as ranges ("firstname_male = first,
// last").
struct NameRange
{
	NameRange() : count(0)
	{
	}

	void add(unsigned int first, int last)
	{
		ranges.push_back(std::pair<unsigned int, int>(first, last));
		count += last - first + 1;
	}

	// The index-th id of all ranges.
	unsigned int get(unsigned int index) const;
	bool empty() const;

	int count;								// the number of ids in all ranges
	std::vector<std::pair<unsigned int, int>> ranges;	// first, last
};

// "scan_for_cargo = good, level" of a [FactionProps] section: the cargo a
// scan looks for.
struct ScanCargo
{
	ScanCargo() : archetype(0), level(0)
	{
	}

	bool operator==(const ScanCargo& other) const
	{
		return archetype == other.archetype && level == other.level;
	}

	unsigned int archetype;					// the good's archetype
	int level;								// 0, 1 or 2
};

// The cargo scan parameters of a [FactionProps] section.
struct ScanParams
{
	ScanParams() : chance(1.0f), announce(true)
	{
	}

	VectorSet<ScanCargo> cargo;				// "scan_for_cargo"
	float chance;							// "scan_chance"
	bool announce;							// "scan_announce"
};

// A [FactionProps] section of missions\faction_prop.ini ("affiliation" is its
// key).
class FactionProps : public CommReferrable
{
public:
	FactionProps();

	bool get_formation(const unsigned int& id, unsigned int& formation) const;	// "formation"
	bool pick_costume(int gender, Costume& costume) const;	// one of the gender's costumes
	bool pick_voice(unsigned int flags, unsigned int& voice) const;	// one with all 'flags'
	bool pick_gender(int& gender) const;	// 1 or 2, by the voices

	std::vector<unsigned int> npc_ships;	// "npc_ship"
	int jump_preference;					// 1 "jumpgate", 2 "jumphole", 0
	ScanParams scan;
	std::vector<unsigned int> goods;		// commodities_per_faction.ini "MarketGood"
	std::vector<unsigned int> assassinate_targets;	// "assassinate_target"
	int legality;							// 1 "lawful", 2 "unlawful", 0
	bool singular;							// "nickname_plurality": singular / plural
	std::map<unsigned int, unsigned int> formations;	// "formation"
	std::vector<Costume> costumes;			// "space_costume"
	std::vector<unsigned int> voices;		// "voice"
	int mc_costume;							// "mc_costume"
};

// The names of a faction's NPCs, read from its [FactionProps] section. A name
// given out is counted as used; a released name comes back 30 s later (a
// timer per kind of name: ReleaseNames).
class FactionNames
{
public:
	FactionNames();
	~FactionNames();

	bool pick_name(unsigned int* first, unsigned int* last, int gender, bool use);
	bool pick_formation(unsigned int& designation, int& number, bool use);
	bool pick_large_ship_name(unsigned int& name, bool use);
	void use_formation(unsigned int designation, int number);
	void release_name(int first, int last, bool now);
	void release_large_ship_name(unsigned int name, bool now);
	void release_formation(int designation, int number, bool now);
	unsigned int get_large_ship_desig() const;
	unsigned int get_short_name() const;
	unsigned int get_text(int index) const;
	unsigned int get_rank_desig(const int& rank) const;
	bool read(INI_Reader& ini);

	unsigned int group;						// "affiliation"
	NameRange female_names;					// "firstname_female"
	NameRange male_names;					// "firstname_male"
	NameRange last_names;					// "lastname"
	NameRange formation_desigs;				// "formation_desig"
	NameRange large_ship_names;				// "large_ship_names"
	unsigned int large_ship_desig;			// "large_ship_desig"
	unsigned int short_name;				// the group's short name
	unsigned int rank_desigs[3];			// "rank_desig" 0 - 2
	unsigned int texts[8];					// text ids; 2 - 4 and 7 from "Legality"
	int middle_rank;						// "rank_desig" 3: the first rank of desig 1
	int high_rank;							// "rank_desig" 4: the first rank of desig 2
	CountedSet<unsigned int> large_ships_used;
	CountedSet<std::pair<unsigned int, unsigned int>> names_used;		// first, last
	CountedSet<std::pair<unsigned int, unsigned int>> formations_used;	// designation, number
	std::list<std::pair<int, int>> names_released;
	std::list<unsigned int> large_ships_released;
	std::list<std::pair<int, int>> formations_released;
};

FactionProps* FindFactionProps(const unsigned int& group);
FactionNames* FindFactionNames(const unsigned int& group);

// Every reputation group.
const VectorSet<unsigned int>& GetFactionGroups();

// missions\faction_prop.ini, equipment\commodities_per_faction.ini and
// missions\empathy.ini, and freed.
void LoadFactionProps(INI_Reader& ini);
void LoadFactionGoods(INI_Reader& ini);
void ClearFactionProps();
void LoadEmpathy(const char* file);
void ClearEmpathy();

// A reputation change of 'amount' towards 'group' (kept within -0.9 .. 0.9);
// 'empathy': the groups that feel with it change by their "empathy_rate" too.
void ApplyBribe(int rep, float amount, unsigned int group, bool empathy);

// The first 'count' groups whose empathy towards 'group' is negative (-1 for
// the rest; the rates are sorted).
void GetFactionNames(unsigned int group, unsigned int* names, unsigned int count);

// How far the reputation is from 'target'.
float GetBribeReputation(int rep, unsigned int group, float target);

// The events of a faction's empathy ([RepChangeEffects] "event").
enum EmpathyEvent
{
	EMPATHY_OBJECT_DESTRUCTION = 0,		// "object_destruction"
	EMPATHY_SUCCESS = 1,				// "random_mission_success"
	EMPATHY_FAILURE = 2,				// "random_mission_failure"
	EMPATHY_ABORTION = 3,				// "random_mission_abortion"
};

// The reputation change of an EmpathyEvent.
float GetEmpathyEvent(unsigned int group, int event);

// SpaceSupport's timer message: gives the first released name of its kind
// back.
void ReleaseNames(const pub::Controller::TimerExpired& timer);

// ---- Solars (SolarFormations, KillableSolar) ------------------------------

// The "solar_type" names of the [KillableSolar] sections and the
// [SolarFormation] "pos" kinds.
extern NamedValue g_solar_kinds[4];

// A [KillableSolar] section.
struct KillableSolar
{
	KillableSolar() : kind(-1), string_id(0), all_factions(false), archetype(0), loadout(0), min_hit_points(0.0f),
		max_hit_points(0.0f), min_difficulty(-1.0f), max_difficulty(-1.0f), zone_types(0), pilot_choices(1)
	{
	}

	ID_String nickname;						// "nickname" (the key of the map as well)
	int kind;								// "solar_type" (g_solar_kinds), -1 none
	int string_id;							// "string_id"
	bool all_factions;						// "faction = all"
	VectorSet<unsigned int> factions;		// "faction": reputation groups
	unsigned int archetype;					// "archetype"
	unsigned int loadout;					// "loadout"
	float min_hit_points;					// "hitpoints" (min [, max])
	float max_hit_points;
	float min_difficulty;					// "difficulty" (min, max), -1 none
	float max_difficulty;
	unsigned long zone_types;				// the zone property bits it may stand in
	int pilot_choices;						// "pilot_choices"
};

// A critical_loot section.
struct VignetteCriticalLoot
{
	VignetteCriticalLoot() : name(0), all_factions(false)
	{
	}

	int why_desired;						// "why_desired": two numbers
	int why_desired2;
	int name;								// "name": a string id
	unsigned int archetype;					// "archetype": an equipment id
	VectorSet<unsigned int> types;			// "type": 1 destroy, 2 tractor, 3 return
	bool all_factions;						// "faction = all"
	VectorSet<unsigned int> factions;		// "faction": reputation groups
};

void ReadKillableSolars(INI_Reader& ini);
const KillableSolar* PickKillableSolar(unsigned int faction, int kind, unsigned long properties, float difficulty);
void ReadVignetteCriticalLoot(INI_Reader& ini);
const VignetteCriticalLoot* FindCriticalLoot(unsigned int faction, unsigned int type);

// ---- Voices (VoiceProperties) ---------------------------------------------

// The flags of a voice ("gender" and the "supports_roles" names);
// combat_lev_3 sets VOICE_COMBAT_LEV_3 (which includes levels 1 and 2).
enum VoiceFlag : unsigned int
{
	VOICE_MALE = 0x1,
	VOICE_FEMALE = 0x2,
	VOICE_COMBAT_LEV_2 = 0x4,
	VOICE_SCAN = 0x8,
	VOICE_HAIL_HAILEE = 0x10,
	VOICE_HAIL_DOCK = 0x20,
	VOICE_DOCKREQUEST_DOCK = 0x40,
	VOICE_DOCKREQUEST_DOCKER = 0x80,
	VOICE_BEHAVIOR = 0x100,
	VOICE_MISC_CHATTER = 0x200,
	VOICE_FIDGET = 0x400,
	VOICE_COMBAT_DOCK = 0x800,
	VOICE_RANDOM_MISSION_SHIP = 0x1000,
	VOICE_MISSION_COMMISSION = 0x2000,
	VOICE_COMBAT_LEV_1 = 0x4000,
	VOICE_COMBAT_LEV_3 = 0xC004,
};

// A voice of the [mVoiceProp] sections (flags: VoiceFlag).
struct VoiceInfo
{
	VoiceInfo() : voice(0), flags(0)
	{
	}

	// All of 'flags' set.
	bool has(unsigned int flags) const;

	// The number of variants the voice has of a line ("permutation_count"; 0
	// if none).
	int get_line_count(const unsigned int& line) const;

	unsigned int voice;						// "voice"
	unsigned int flags;
	std::map<unsigned int, unsigned int> lines;	// "permutation_count = line, count"
};

// The entry of a voice (0 if it has none); the [mVoiceProp] sections.
VoiceInfo* FindVoiceInfo(const unsigned int& voice);
void LoadVoiceProperties(INI_Reader& ini);

#endif // CONTENTINTERNAL_H
