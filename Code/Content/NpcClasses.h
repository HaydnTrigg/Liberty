#pragma once

#ifndef NPCCLASSES_H
#define NPCCLASSES_H

#include <stdio.h>

#include <algorithm>
#include <list>
#include <map>
#include <utility>
#include <vector>

#include <Common/AIOps.h>
#include <Common/CommReferrable.h>
#include <Common/Costume.h>
#include <Common/FmtStr.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Common/Personality.h>
#include <Common/TString.h>
#include <Common/weighted_vector.h>
#include <DACOM/TSmartPointer.h>
#include <Server/pub.h>
#include <x86math/3dMath.h>

#include "ContentBase.h"
#include "ZoneEncounters.h"

/*
 * NpcClasses.h
 *
 * The objects in space that the content controls, and what they are built
 * from:
 *
 *	- RepInstance, a reference counted pub::Reputation instance (NpcRep: one
 *	  with a generated name);
 *	- ObjDistance, the space object of an NPC; NpcPersonality, an object of
 *	  a system file with a personality and a state graph; NpcDirectives, an
 *	  object that works through a list of directives (NpcDirective,
 *	  DirectiveList); NpcShip, an NPC ship that creates its space object and
 *	  answers the AI's content callbacks;
 *	- the meta behaviours of the NPC ships (MetaBehavior and its
 *	  descriptions, the route / trade / guide behaviours, BehaviorTask);
 *	- the records of the NPCs (SpaceNpc, NpcCharacter, NpcShipArch, the name
 *	  and reputation infos);
 *	- SystemInfo, what the content keeps of a star system: its NPC objects
 *	  and ships, the solars it spawned, its players, zones (SystemZone with
 *	  its ZonePopulation), patrol paths (SystemPatrolPath) and trade lanes.
 *
 * The functions declared here are defined by the object that owns them (see
 * content-headers.md).
 */

class MetaBehavior;
class MetaBehaviorInfo;
class NpcPersonality;
class NpcRep;
class RefList;
class RepInstance;
struct SpawnLocation;
struct NpcShipArch;
struct ShipTypeKills;
struct SystemEncounters;
struct SystemPathLabel;
struct TradeLaneRingInfo;

// A patrol path of a system (below); the behaviours and the system's target
// tables use it under these names.
struct SystemPatrolPath;
typedef SystemPatrolPath PatrolPath;
typedef SystemPatrolPath NpcTargetTable;

// A trade lane of a system (TradeLane, below).
typedef TradeLane SystemLane;

// The mission base information of a base, or null.
BaseInfo* FindBaseInfo(const unsigned int& base);

// A jump gate or hole of a system (SystemInfo::connections).
struct SystemConnection
{
	unsigned int object;
	unsigned int type;					// 1 a jump gate, 2 a jump hole (Server's CONNECTION_*); a faction's "jump_preference" picks one
	Vector position;
	unsigned int system;				// where it leads
	unsigned int destination;			// the object it leads to, in 'system'
};

// ---- Directives ---------------------------------------------------------

// The types of the NPC directives (NpcDirective::get_type, CreateDirective;
// the [ObjList] key of each in its comment). 0x17 and 0x18 are not used.
enum NpcDirectiveType
{
	NPC_DIRECTIVE_AVOIDANCE = 0x00,					// "Avoidance"
	NPC_DIRECTIVE_DELAY = 0x01,						// "Delay"
	NPC_DIRECTIVE_IDLE = 0x02,						// "Idle"
	NPC_DIRECTIVE_GOTO_SHIP = 0x03,					// "GotoShip"
	NPC_DIRECTIVE_GOTO_SPLINE = 0x04,				// "GotoSpline"
	NPC_DIRECTIVE_GOTO_VEC = 0x05,					// "GotoVec"
	NPC_DIRECTIVE_TRAIL = 0x06,						// "Trail"
	NPC_DIRECTIVE_FOLLOW = 0x07,					// "Follow"
	NPC_DIRECTIVE_GUIDE = 0x08,						// "Guide"
	NPC_DIRECTIVE_GUIDE_SHIP = 0x09,				// "GuideShip"
	NPC_DIRECTIVE_FACE = 0x0A,						// "Face"
	NPC_DIRECTIVE_SET_LIFE_TIME = 0x0B,				// "SetLifeTime"
	NPC_DIRECTIVE_SET_PRIORITY = 0x0C,				// "SetPriority"
	NPC_DIRECTIVE_STAY_IN_RANGE = 0x0D,				// "StayInRange"
	NPC_DIRECTIVE_STAY_OUT_OF_RANGE = 0x0E,			// "StayOutOfRange"
	NPC_DIRECTIVE_MAKE_NEW_FORMATION = 0x0F,		// "MakeNewFormation"
	NPC_DIRECTIVE_FOLLOW_PLAYER = 0x10,				// "FollowPlayer"
	NPC_DIRECTIVE_BREAK_FORMATION = 0x11,			// "BreakFormation"
	NPC_DIRECTIVE_CANCEL_OBJECTIVE = 0x12,			// "CancelObjective"
	NPC_DIRECTIVE_DOCK = 0x13,						// "Dock"
	NPC_DIRECTIVE_INSTANT_TRADELANE = 0x14,			// "InstantTradelane"
	NPC_DIRECTIVE_LAUNCH = 0x15,					// "Launch"
	NPC_DIRECTIVE_WAIT_FOR_PLAYER_MANEUVER = 0x16,	// "WaitForPlayerManeuver"
	NPC_DIRECTIVE_TRACTOR_BEAM = 0x19,				// no key
};

// A directive of an NPC's directive list (the [ObjList] lines; CreateDirective
// makes one per type, Directives.h). Each holds the pub::AI operation it
// submits; 'name' is the line it was read from.
class NpcDirective : public RefCounted
{
public:
	// False: done, go on with the next one.
	virtual bool execute(NpcDirectives* npc) = 0;

	virtual void read(INI_Reader& ini)
	{
	}

	virtual int get_type() = 0;
	virtual void dump(FILE* stream);

	// The name from the reader's current line.
	void set_name(INI_Reader& ini)
	{
		name = ini.get_line_ptr();
	}

	TString<256> name;
};

// "Dock" (type 0x13): docks with a target; the target, its docking point and
// the reservation come from the ship's dock reservation. 'pace_name' is the
// object to keep pace with.
class NpcDockDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_DOCK;
	}

	void set_target(const unsigned int& target, const unsigned int& index);

	pub::AI::DirectiveDockOp op;
	TString<48> pace_name;
};

// The base of the go-to directives ("GotoShip", "GotoSpline", "GotoVec":
// Directives.h): a position or an object. 'target' is the value
// NpcShip::report_target sends with CONTENT_MSG_SHIP_TARGET (1 by default).
class NpcGotoDirective : public NpcDirective
{
public:
	void set_target(const Vector& position, float range, float thrust, unsigned int pace, bool no_cruise, bool cruise);
	void set_target(const unsigned int& target, float range, float thrust);

	pub::AI::DirectiveGotoOp op;
	int target;
};

// "Delay" (type 1): waits.
class NpcDelayDirective : public NpcDirective
{
public:
	virtual bool execute(NpcDirectives* npc);
	virtual void read(INI_Reader& ini);

	virtual int get_type()
	{
		return NPC_DIRECTIVE_DELAY;
	}

	void set_delay(float delay);

	pub::AI::DirectiveDelayOp op;
};

// A new directive of a type (COM style: a COMPTR of the class through its
// void**); false for an unknown type.
bool CreateDirective(int type, void** directive);

// A new directive of a type whose operation runs at 'priority' (the
// operation's BaseOp::fireWeapons; T is the directive class of the type).
template <class T> void NewDirective(int type, COMPTR<T>& directive, int priority)
{
	CreateDirective(type, directive);
	directive->op.fireWeapons = priority;
}

// The directives of an [ObjList] section (one per line) into 'list', its
// "nickname" into 'nickname'.
void ReadObjList(INI_Reader& ini, RefList& list, ID_String& nickname);

// A list of directives that holds a reference to each.
class DirectiveList : public std::list<NpcDirective*>
{
public:
	typedef std::list<NpcDirective*> base;

	DirectiveList()
	{
	}

	DirectiveList(const DirectiveList& other)
	{
		*this = other;
	}

	~DirectiveList()
	{
		release_all();
	}

	DirectiveList& operator=(const DirectiveList& other)
	{
		release_all();
		base::operator=(other);
		for (iterator it = begin(); it != end(); ++it)
		{
			(*it)->AddRef();
		}
		return *this;
	}

	void release_all()
	{
		for (iterator it = begin(); it != end(); ++it)
		{
			(*it)->Release();
		}
		clear();
	}

	void add(NpcDirective* directive)
	{
		push_back(directive);
		directive->AddRef();
	}

	void add_front(NpcDirective* directive)
	{
		push_front(directive);
		directive->AddRef();
	}

	// Drops the reference and the element; the element after it.
	iterator release(iterator it)
	{
		if (*it != nullptr)
		{
			(*it)->Release();
		}
		return erase(it);
	}
};

// The dock reservation of a ship (false if it has none).
bool FindDockReservation(const unsigned int& ship, unsigned int& target, unsigned int& index, unsigned int* terminal);

// The personality of a pilot (by nickname id) from its blocks.
bool LoadPilotPersonality(const unsigned int& pilot, pub::AI::Personality& personality);

// The player of a ship, or null.
MPlayer* FindPlayerByShip(const unsigned int& ship);

// The archetypes of a ship class (missions\shipclasses.ini), or null.
VectorSet<unsigned int>* FindShipClass(const unsigned int& ship_class);

// ---- Formations of the directive NPCs -------------------------------------

// A list of directive NPCs (a wing).
typedef std::list<NpcDirectives*> NpcList;

// Every directive NPC of the group 'leader' (the NPC ships of the systems,
// then the players' ships), ordered by the position in the formation.
void CollectFollowers(std::vector<NpcDirectives*>& followers, int leader);
// ... the NPC ships only.
void CollectWing(std::vector<NpcDirectives*>& wing, int leader);
void FormUpShips(std::list<NpcShipInfo>& ships, const Formation* formation, const Transform& spawn);
void AddGroupPlayers(NpcDirectives* npc, std::list<NpcDirectives*>& ships);
void FormShips(std::list<NpcDirectives*>& ships, const Formation* formation, bool join);
void BreakFormation(NpcDirectives* npc);
void UpdateFormation(NpcDirectives* npc);
bool IsInView(const Vector& position, const Transform& view, const float& range, const float& angle);
int CountShipsInView(SystemInfo* system, const Transform& view, const float& near_range, const float& range,
	const unsigned int* member);

// ---- Reputation instances -----------------------------------------------

// A pub::Reputation instance, reference counted.
class RepInstance : public RefCounted
{
public:
	// 'owner' is not used.
	RepInstance(const void* owner);
	virtual ~RepInstance();

	int get_rep() const;
	unsigned int get_affiliation() const;

	int rep;							// -1: none
};

// ---- NPC objects --------------------------------------------------------

// What an ObjDistance is built from (the first base of the derived records).
struct NpcObjectInfo
{
	NpcObjectInfo();
	~NpcObjectInfo();

	COMPTR<RepInstance> rep;
	BaseInfo* base;						// "base"
	TString<48> nickname;				// "nickname"
	SystemInfo* system;
	int hit_points;						// -1: full
};

// The space object an NPC of the content controls.
class ObjDistance
{
public:
	// One of the last ships that attacked the object, and how angry that made
	// it.
	struct Attacker
	{
		Attacker()
		{
			clear();
		}

		void clear()
		{
			ship = 0;
			anger = 0;
			first_time = 0;
			last_time = 0;
			anger_time = 0;
			warned = false;
			hostile = false;
		}

		unsigned int ship;				// 0: free
		float anger;
		float first_time;
		float last_time;				// the oldest is replaced
		float anger_time;				// when the hits last added anger by the time (a gap of more than a second starts it anew)
		bool warned;
		bool hostile;
	};

	// A comm in progress.
	struct Comm
	{
		unsigned int id;
		unsigned int voice;
		unsigned int receiver;
		float unknown0C;
	};

	ObjDistance(const NpcObjectInfo* info);
	virtual ~ObjDistance();

	unsigned int get_id() const
	{
		return id;
	}

	TString<48> get_nickname() const
	{
		return nickname;
	}

	void cancel_comm(unsigned int, unsigned int comm, bool);
	void set_comms(const std::vector<Comm>& list);
	unsigned int get_affiliation() const;
	int get_rep() const;
	void set_system(SystemInfo* sys);
	SystemInfo* get_system() const;
	Transform get_transform() const;
	Vector get_position() const;
	Matrix get_orientation() const;
	void get_motion(Vector& velocity, Vector& angular) const;
	bool get_attacker(unsigned int ship, Attacker*& attacker);

	unsigned int id;					// the space object
	RepInstance* rep;
	BaseInfo* base;
	SystemInfo* system;
	Attacker attackers[8];
	TString<48> nickname;
	std::vector<Comm> comms;
};

// What an NpcPersonality is built from.
struct NpcPersonalityInfo : public NpcObjectInfo, public CommReferrable
{
	NpcPersonalityInfo() : state_graph(-1), has_personality(false), rep_group(-1)
	{
	}

	int state_graph;					// "behavior"
	pub::AI::Personality personality;	// "pilot"
	bool has_personality;
	unsigned int rep_group;				// "reputation"
};

// An NPC object of a system file ("Object" blocks) with a personality and a
// state graph.
class NpcPersonality : public ObjDistance, public CommReferrable, public pub::AI::ContentCallback
{
public:
	NpcPersonality(const NpcPersonalityInfo* info);

	// A key of an "Object" block into 'info'; false if it is not one.
	static bool read_value(INI_Reader& ini, NpcPersonalityInfo& info);

	virtual bool is_in_combat() const;
	void delete_rep();
	void submit_state(bool submit);

	virtual void combat_state_notification(CSNType type, unsigned int, unsigned int);

	bool in_combat;
	int state_graph;
	pub::AI::Personality personality;
	bool has_personality;
};

// What an NpcDirectives is built from.
struct NpcDirectivesInfo : public NpcObjectInfo
{
	NpcDirectivesInfo() : formation(0), formation_position(-1), leader(-1), controller(0),
		priority(static_cast<pub::AI::DirectivePriority>(0)), ship_arch(0)
	{
	}

	const std::vector<unsigned int>& get_members() const
	{
		return members;
	}

	uintptr_t get_formation() const
	{
		return formation;
	}

	unsigned int get_formation_position() const
	{
		return formation_position;
	}

	int get_leader_id() const
	{
		return leader;
	}

	unsigned int get_controller() const
	{
		return controller;
	}

	pub::AI::DirectivePriority get_priority() const
	{
		return priority;
	}

	unsigned int get_ship_arch() const
	{
		return ship_arch;
	}

	std::vector<unsigned int>::iterator find_member(const unsigned int& id)
	{
		return members.find(id);
	}

	uintptr_t formation;				// the Formation (a pointer; NpcDirectives::formation)
	unsigned int formation_position;	// the position in the formation (NpcDirectives::formation_position)
	int leader;							// the group id (-1: none)
	VectorSet<unsigned int> members;	// the ship classes
	DirectiveList directives;
	unsigned int controller;			// the controller the NPC reports to
	pub::AI::DirectivePriority priority;
	unsigned int ship_arch;
};

// An NPC object that works through a list of directives (NPC ships and the
// players' ships).
class NpcDirectives : public ObjDistance, public pub::AI::DirectiveCallback
{
public:
	// A ship and the threat it has added up to.
	typedef std::pair<unsigned int, float> Threat;

	NpcDirectives(const NpcDirectivesInfo* info);

	// An NPC ship (false: a player's ship).
	virtual bool is_npc_ship()
	{
		return false;
	}

	// The ship fights (CONTENT_MSG_COMBAT_STATE: engaging).
	virtual bool is_in_combat()
	{
		return in_combat;
	}

	virtual COMPTR<NpcDirective>* get_current();
	virtual void release_current();

	virtual void directive_event(unsigned int, unsigned int);

	unsigned int get_cargo_hold_size() const;
	unsigned int get_cargo_occupied() const;
	void add_threat(const unsigned int& ship, float value);
	void get_top_threats(unsigned int& player, unsigned int& any) const;

	std::vector<unsigned int>::const_iterator find_member(const unsigned int& id) const
	{
		return std::find(members.begin(), members.end(), id);
	}

	bool is_member(const unsigned int& id) const;
	bool is_class_member(const unsigned int& arch) const;
	NpcDirectives* get_leader();
	void set_leader(int leader, unsigned int, uintptr_t);
	void set_lane_rings(const unsigned int& a, const unsigned int& b);
	bool in_trade_lane() const;
	void get_lane_rings(unsigned int& a, unsigned int& b) const;

	void reset_directives()
	{
		directives.release_all();
		current_it = directives.end();
	}

	DirectiveList get_directives() const
	{
		return directives;
	}

	void cancel_directives();
	void add_directive(NpcDirective* directive);
	void set_directives(const DirectiveList& list, pub::AI::DirectivePriority priority);
	void copy_directives(const NpcDirectives& other);
	void next_directive();
	void restart_directives();
	bool directives_done() const;
	bool submit_directive(pub::AI::BaseOp* op);
	pub::AI::DirectivePriority get_priority() const;
	void set_priority(const pub::AI::DirectivePriority& priority);

	// The controller (content object) the NPC reports to.
	unsigned int get_controller() const
	{
		return controller;
	}

	// A ship of the space population (its controller is SpacePop's).
	bool is_space_pop() const;

	// The position in the formation (0: the leader).
	int get_formation_position() const
	{
		return formation_position;
	}

	// The id of the ship's group (-1: none).
	int get_leader_id() const
	{
		return leader;
	}

	bool in_combat;						// the ship fights (CONTENT_MSG_COMBAT_STATE: engaging)
	bool being_scanned;					// a scan task picked it as its target
	unsigned int lane_entry_ring;		// the ring it entered a trade lane at (0: not in a lane)
	unsigned int lane_end_ring;			// the lane's last ring in its direction
	std::vector<unsigned int> members;	// the ship classes
	unsigned int ship_arch;
	std::vector<Threat> threats;
	unsigned int formation_position;	// the position in the formation (0: the leader)
	uintptr_t formation;				// the Formation (a pointer)
	int leader;							// the group id (-1: none)
	DirectiveList directives;
	DirectiveList::iterator current_it;
	pub::AI::DirectivePriority priority;
	COMPTR<NpcDirective> current;
	unsigned int controller;			// the controller (content object) it reports to
};

// Whether the NPC follows a leader.
inline bool IsFollower(NpcDirectives* npc)
{
	return npc->formation_position != 0 && npc->leader != -1;
}

// ---- NPC records --------------------------------------------------------

// The head, body and accessories of a "space_costume" / "costume" value.
bool ReadSpaceCostume(Costume& costume, INI_Reader& ini);

// A space NPC of a mission or an encounter ([NPC] blocks).
struct SpaceNpc
{
	SpaceNpc();

	unsigned int affiliation;			// "affiliation" (-1)
	int individual_name;				// "individual_name"
	ID_String npc_ship_arch;			// "npc_ship_arch"
	ID_String unknown0C;
	Costume costume;					// "space_costume"
	unsigned int voice;					// "voice"
	ID_String nickname;					// "nickname"
};

bool ReadSpaceNpc(ID_String& nickname, SpaceNpc& npc, INI_Reader& ini);

// What an NPC's name is made of.
struct NpcNameInfo
{
	NpcNameInfo();
	NpcNameInfo(unsigned int rank, int kind, unsigned int number, unsigned int first_name, unsigned int last_name);

	unsigned int rank;					// 0: a pilot without a rank (a name and a call sign)
	unsigned int first_name;			// 0: pick one
	unsigned int last_name;
	int kind;							// 1 by default
	unsigned int number;
	bool unknown14;
	int level;							// the formation designation
	unsigned int ship_arch;
};

// What an NPC's reputation instance is allocated with.
struct NpcRepInfo
{
	NpcRepInfo() : gender(0), affiliation(-1)
	{
	}

	FmtStr name;
	FmtStr call_sign;
	int gender;
	unsigned int affiliation;
};

// The reputation instance of an NPC; its destructor gives the names back to
// the faction's name tables.
class NpcRep : public RepInstance
{
public:
	NpcRep(const NpcRepInfo& info);
	virtual ~NpcRep();

	bool get_first_name(int& first) const;
	bool get_last_name(int& last) const;
	bool get_wing_number(int& value) const;

	// The live ones.
	static int count;
};

bool CreateNpcRep(const NpcRepInfo& info, RepInstance** rep);
bool CreateNpcRep(const SpaceNpc& npc, RepInstance** rep);
bool PickNpcGender(unsigned int faction, NpcRepInfo& info);
bool CreateNpcName(unsigned int faction, const NpcNameInfo& name, NpcRepInfo& info, bool personal);

// The parts of an NpcRep's name (the values of its two mad libs).
bool GetCallSign(const FmtStr& name, const FmtStr& call_sign, int& letter, int& number);
bool GetLargeShipName(const FmtStr& name, const FmtStr& call_sign, int& ship_name);
bool GetFirstName(const FmtStr& name, const FmtStr& call_sign, int& first);
bool GetLastName(const FmtStr& name, const FmtStr& call_sign, int& last);
bool GetWingNumber(const FmtStr& name, const FmtStr& call_sign, int& value);

// An [NPCShipArch] record.
struct NpcShipArch
{
	NpcShipArch() : ship_arch(0), loadout(0), state_graph(-1), level(0)
	{
	}

	int get_level() const;

	ID_String nickname;
	unsigned int ship_arch;				// "ship_archetype"
	unsigned int loadout;				// "loadout"
	ID_String pilot;					// "pilot"
	int state_graph;					// "state_graph" (-1: none)
	VectorSet<unsigned int> npc_class;	// "npc_class"
	int level;							// "level" (the digits of the value)
};

extern std::map<unsigned int, NpcShipArch> g_npc_ship_archs;

const NpcShipArch* FindNpcShipArch(const unsigned int& nickname, const std::map<unsigned int, NpcShipArch>& archs);
const NpcShipArch* FindNpcShipArchByShip(unsigned int ship_arch, const std::map<unsigned int, NpcShipArch>& archs);
void LoadNpcShipArchs(INI_Reader& ini, std::map<unsigned int, NpcShipArch>& archs);
void ClearNpcShipArchs();

// What a GF_NPC / bar NPC looks like and who it is.
struct NpcCharacter
{
	NpcCharacter();
	bool read_value(INI_Reader& ini, ID_String& nickname);
	bool is_valid() const;

	Costume costume;					// base_appr / head / body / lefthand / righthand / accessory
	unsigned int voice;
	int individual_name;
	unsigned int affiliation;			// -1
	ID_String nickname;
};

// The values of an NPC section into 'npc'; true when the NPC is complete (a
// nickname, a body, a voice and an individual name).
bool ReadNpcCharacter(ID_String& nickname, NpcCharacter& npc, INI_Reader& ini);

// The NPCs by nickname.
extern std::map<unsigned int, NpcCharacter> g_npc_characters;

// CONTENT_MSG_COMBAT_STATE: what the AI told an NPC about its fight.
struct CombatStateMessage
{
	pub::AI::ContentCallback::CSNType type;
	unsigned int sender;
	unsigned int receiver;
	unsigned int system;
};

// ---- Meta behaviours ----------------------------------------------------

// What CreateMetaBehavior makes a behaviour from.
class MetaBehaviorInfo : public RefCounted
{
public:
	MetaBehaviorInfo(int type, NpcShip* owner) : type(type), owner(owner)
	{
	}

	int type;							// MetaBehaviorType
	NpcShip* owner;
};

// The route of a route behaviour.
struct MetaBehaviorRoute
{
	MetaBehaviorRoute() : type(0), ring(0), ring2(0), home(0)
	{
	}

	// A patrol along a path.
	struct Patrol
	{
		Patrol() : path(nullptr), path_end(-1), path_start(-1), path_direction(0)
		{
		}

		Vector start;					// type 7: where the ship starts (not initialised)
		Vector target;					// type 7: where it flies first (not initialised)
		PatrolPath* path;
		int path_end;
		int path_start;
		int path_direction;				// 1 or -1
	};

	int type;							// 2: a path of bases, 1: a trade lane, 7: placed by the patrol spawn
	unsigned int ring;					// type 1: the lane's ring
	unsigned int ring2;					// type 1: the next ring
	unsigned int home;					// type 2
	Patrol patrol;
};

// The description of the route behaviours (trade, wander, patrol, nothing).
class MetaBehaviorParams : public MetaBehaviorInfo
{
public:
	MetaBehaviorParams();
	MetaBehaviorParams(int type, NpcShip* owner);

	void set_route(const unsigned int& home, const unsigned int& destination, const std::vector<unsigned int>& bases,
		const int& rep);
	void get_route(unsigned int& home, unsigned int& destination, BaseInfo** home_base, BaseInfo** destination_base) const;
	// The base of an object: its docking target, or for a jump gate a random
	// base of the system behind it that has a faction entry for 'rep'.
	// ('bases' is not used.)
	BaseInfo* find_base(const unsigned int& object, std::vector<unsigned int> bases, const int& rep);

	MetaBehaviorRoute route;
	const unsigned int* zone;			// the zone a wanderer stays in
	unsigned int good;					// trade: the good carried (TradeBehavior::good)
	unsigned int wanted_good;			// trade: the good it wants (TradeBehavior::wanted_good)
	unsigned int home;
	unsigned int destination;
	BaseInfo* home_base;
	BaseInfo* destination_base;
};

// The description of an INI section: its type and the section's line.
class MetaBehaviorDef : public MetaBehaviorInfo
{
public:
	MetaBehaviorDef(int type, NpcShip* owner);

	virtual void read(INI_Reader& ini)
	{
	}

	// The line of the section, then its values.
	void read_section(INI_Reader& ini)
	{
		line = ini.get_line_ptr();
		read(ini);
	}

	TString<256> line;
};

// A behaviour of an NPC ship: what directives it gets.
class MetaBehavior : public RefCounted
{
public:
	MetaBehavior(const MetaBehaviorInfo* info);

	virtual MetaBehavior* clone() const = 0;
	// Gives the owner its directives.
	virtual void apply() = 0;
	virtual void reset() = 0;
	virtual void directive_event(unsigned int, unsigned int) = 0;

	virtual void handle_event(int event, const void* data)
	{
	}

	virtual void set_owner(NpcShip* owner)
	{
		this->owner = owner;
	}

	virtual bool is_done() const
	{
		return done;
	}

	virtual int get_type() const
	{
		return type;
	}

	virtual void scan_state_change(bool scanning)
	{
	}

	// Where the ship is to go: kind 2 the object 'object', 3 the position
	// 'position' (within 'radius').
	virtual bool get_destination(int& kind, Vector& position, unsigned int& object, float& radius)
	{
		return false;
	}

	virtual void get_route(unsigned int& home, unsigned int& destination, BaseInfo** home_base, BaseInfo** destination_base)
	{
		destination = 0;
		home = 0;
		if (home_base != nullptr)
		{
			*home_base = nullptr;
		}
		if (destination_base != nullptr)
		{
			*destination_base = nullptr;
		}
	}

	virtual void refresh()
	{
	}

	NpcShip* owner;
	int type;							// MetaBehaviorType
	bool done;
};

// A behaviour between two objects (home and destination, with their mission
// bases if they have any).
class RouteBehavior : public MetaBehavior
{
public:
	RouteBehavior(const MetaBehaviorParams* params) : MetaBehavior(params)
	{
		params->get_route(home, destination, &home_base, &destination_base);
	}

	virtual void reset()
	{
	}

	virtual bool get_destination(int& kind, Vector& position, unsigned int& object, float& radius);
	virtual void get_route(unsigned int& home, unsigned int& destination, BaseInfo** home_base, BaseInfo** destination_base);

	// Home and destination change places.
	virtual void reverse_route();
	// 20 - 30 s.
	virtual void wait();
	virtual void launch();
	// At the destination.
	virtual void dock();
	// What the comm lines say is left of the route: a patrol's waypoints
	// (GCS asks every route behaviour, whatever kind it is).
	virtual int get_waypoints_left()
	{
		return 0;
	}

	unsigned int home;
	unsigned int destination;
	BaseInfo* home_base;
	BaseInfo* destination_base;
};

// A step of a behaviour that makes directives.
class BehaviorTask
{
public:
	BehaviorTask(NpcShip* owner) : owner(owner)
	{
	}

	virtual BehaviorTask* clone() const = 0;
	virtual int get_kind() = 0;
	// 1 running, 3 done.
	virtual int get_status() = 0;

	virtual int handle_event(int event, const void* data)
	{
		return get_status();
	}

	// The next directives.
	virtual int update(DirectiveList& directives) = 0;

	virtual void set_owner(NpcShip* owner)
	{
		this->owner = owner;
	}

	virtual ~BehaviorTask()
	{
	}

	NpcShip* owner;
};

// A trader's approach to its destination: to the object's position, within
// its radius + 3000.
class ApproachTask : public BehaviorTask
{
public:
	ApproachTask(NpcShip* owner, const Vector& position, float radius) : BehaviorTask(owner), state(0),
		position(position), radius(radius), unknown1C(0)
	{
	}

	ApproachTask(const ApproachTask& other) : BehaviorTask(other), state(other.state), position(other.position),
		radius(other.radius), unknown1C(0)
	{
	}

	virtual BehaviorTask* clone() const;

	virtual int get_kind()
	{
		return 1;
	}

	virtual int get_status()
	{
		return state == 4 ? 3 : 1;
	}

	virtual int update(DirectiveList& directives);
	bool wait_for_followers(DirectiveList& directives);

	int state;
	Vector position;
	float radius;
	unsigned int unknown1C;				// 0, never read
};

// "trade": to the destination, dock, wait, launch, back home.
class TradeBehavior : public RouteBehavior
{
public:
	TradeBehavior(const MetaBehaviorParams* params);
	TradeBehavior(const TradeBehavior& other);

	~TradeBehavior()
	{
		delete task;
	}

	MetaBehavior* clone() const override;
	void apply() override;

	void reset() override
	{
		state = 0;
	}

	void directive_event(unsigned int, unsigned int) override
	{
		apply();
	}

	void set_owner(NpcShip* owner) override
	{
		this->owner = owner;
		task->set_owner(owner);
	}

	bool get_destination(int& kind, Vector& position, unsigned int& object, float& radius) override;
	void reverse_route() override;

	// The good the trader carries.
	virtual unsigned int get_good()
	{
		return good;
	}

	// As shipped: a trader answers the comm lines' waypoint question with
	// the good it carries (the shipped game read the same vtable slot).
	int get_waypoints_left() override
	{
		return static_cast<int>(good);
	}

	// The good it wants.
	virtual unsigned int get_wanted_good()
	{
		return wanted_good;
	}

	int state;
	BehaviorTask* task;
	unsigned int good;	// the good it carries
	unsigned int wanted_good;	// the good it wants
};

// A behaviour of an INI definition.
class GuideBehavior : public MetaBehavior
{
public:
	GuideBehavior(const MetaBehaviorDef* def) : MetaBehavior(def), line(def->line)
	{
	}

	TString<256> line;
};

// The behaviour of a description.
bool CreateMetaBehavior(const MetaBehaviorInfo* info, COMPTR<MetaBehavior>& behavior);
// The [MB_GOTOGUIDE] / [MB_DOCKGUIDE] sections of a [MetaBehavior] block.
void ReadMetaBehaviorDefs(INI_Reader& ini, RefList& defs, ID_String& nickname);

// Adds the ship classes of an archetype; false if the archetype has no [Ship]
// entry.
bool GetShipClasses(unsigned int ship_arch, VectorSet<unsigned int>& classes);

// The personality of a pilot with a [JobBlock] laid over it.
bool LoadPilot(const ID_String& pilot, const ID_String& job, pub::AI::Personality& personality);

// ---- NPC ships ----------------------------------------------------------

// What an NPC ship is built from.
struct NpcShipInfo : public NpcDirectivesInfo
{
	NpcShipInfo();

	bool unknown78;												// NpcShip::unknown5A8; never set (false)
	unsigned int loadout;
	std::vector<std::pair<unsigned int, unsigned int>> cargo;	// good, count
	Matrix orientation;					// the identity
	Vector position;
	int state_graph;					// -1: "NOTHING"
	Costume costume;
	unsigned int voice;
	COMPTR<MetaBehaviorInfo> behavior;
	ID_String pilot;
	float despawn_time;					// the despawn time (NpcShip::despawn_time; -1: never)
	float despawn_timer;				// the despawn countdown's start (NpcShip::despawn_timer; 24)
	float unknown10C;					// NpcShip::unknown1C0 (500)
	int dock_index;						// the docking point it launches from (-1: any)
	unsigned int spawn_object;			// the object it comes out of (0: none); not a gate: the behaviour waits for the directives
	std::list<unsigned int> labels;		// the ship's mission labels (NpcShip::labels)
	pub::AI::Personality personality;
	int creation_type;					// 2
	int level;
};

void ApplyNpcShipArch(NpcShipInfo& info, const NpcShipArch* arch, const ID_String* pilot, const ID_String* extra);
bool SetNpcShipArch(NpcShipInfo& info, const unsigned int& arch, const ID_String* pilot, const ID_String* extra);
bool PickNpcLooks(unsigned int faction, int gender, NpcShipInfo& info);

// An NPC ship.
class NpcShip : public NpcDirectives, public pub::AI::ContentCallback
{
public:
	NpcShip(const NpcShipInfo* info);
	virtual ~NpcShip();

	virtual bool is_npc_ship()
	{
		return true;
	}

	virtual pub::AI::Personality* get_personality();
	virtual int get_faction_list(unsigned int* list, int max);

	virtual void directive_event(unsigned int, unsigned int);

	virtual void follow_event(unsigned int, unsigned int, FollowStatusType, float);
	virtual void tether_object_event(unsigned int, unsigned int, TetherStatusType, const Vector&);
	virtual void lead_object_event(unsigned int, unsigned int, LeadProgressType, float, const Vector&);
	virtual void ship_in_sights_event(unsigned int);
	virtual bool request_flee_destination(unsigned int, FleeReason, FleeDestinationType&, Vector&, unsigned int&, float&);
	virtual void scan_state_change(bool);
	virtual void combat_state_notification(CSNType type, unsigned int, unsigned int);
	virtual void combat_drift_event();
	virtual CreationType get_creation_type();

	int get_rank() const;
	void set_flee_position(const Vector& position, const float& distance);
	void set_flee_object(const unsigned int& object, const float& distance, bool);

	// Remembers the player that hailed the ship, and when (the game time).
	void set_hailed_by(MPlayer* player);

	MPlayer* get_hailed_by() const
	{
		return hailed_by;
	}

	double get_hail_time() const
	{
		return hail_time;
	}

	void clear_flee();
	// No voice lines.
	void set_quiet(bool quiet);
	bool is_quiet() const;
	void report_target();
	void destroy();

	// The despawn time (-1: never).
	float get_despawn_time() const
	{
		return despawn_time;
	}

	void set_despawn_time(float time)
	{
		despawn_time = time;
	}

	void set_despawn_timer(float value)
	{
		despawn_timer = value;
	}

	void relocate(SystemInfo* system, const Vector* position, const Matrix* orientation);
	void set_behavior(MetaBehaviorInfo& info, bool start);
	void set_behavior(MetaBehavior* behavior, bool start, bool);
	void update_behavior(unsigned int, const void*);
	// The meta behaviour's type, 0 without one (2 a trader, 3 / 4 a patrol).
	int get_behavior_type();
	MetaBehavior* get_behavior();

	bool has_label(const unsigned int& label)
	{
		return std::find(labels.begin(), labels.end(), label) != labels.end();
	}

	// The reputation instance.
	NpcRep* get_ship_rep();

	COMPTR<MetaBehavior> behavior;
	std::list<unsigned int> labels;		// the mission labels of the ship
	int flee_mode;						// 0: ask the behaviour, 1: a position, 2 / 3: an object
	float flee_distance;
	Vector flee_position;
	unsigned int flee_object;
	MPlayer* hailed_by;
	double hail_time;					// -1
	bool unknown1B0;
	bool quiet;							// no voice lines
	int creation_type;
	int report_countdown;				// 5; report_target counts it down and reports at 0
	float despawn_time;					// the despawn time (-1: never)
	float unknown1C0;
	unsigned int loadout;
	float despawn_timer;				// the despawn countdown (< 0: off; the ship goes at 0)
	ID_String pilot;					// the pilot of the ship's NpcShipArch
	pub::AI::Personality personality;
	bool unknown5A8;
	ID_String encounter;				// the [EncounterParameters] nickname of the encounter that made it
};

// ---- Systems ------------------------------------------------------------

// An object near a patrol path, and the indices of the path's points it is
// within 5000 of. Found by the object alone.
struct PatrolPathObject
{
	PatrolPathObject(unsigned int object) : object(object)
	{
	}

	bool operator==(const PatrolPathObject& other) const
	{
		return object == other.object;
	}

	unsigned int object;
	std::vector<int> points;
};

// An object closer than this (squared) to a point of a patrol path is near
// the path (SystemPatrolPath::add_object; SystemInfo looks for the solars
// a path passes that far from it).
const float PATH_OBJECT_RANGE_SQUARED = 5000.0f * 5000.0f;

// A patrol path of a system (PatrolPath, NpcTargetTable): the zones of one
// path label in path order, the points they make (the middle between two
// zones; the ends of the first and the last zone, or the middle between them
// when they are within 5000: a loop), the objects near the points, and which
// zones of the path are where on it.
struct SystemPatrolPath
{
	// The zones [first, last) of one path.
	SystemPatrolPath(SystemPathLabel* const& first, SystemPathLabel* const& last, SystemInfo* system);

	// The path's points within 5000 of 'position': 'object' is added to the
	// objects with their indices.
	bool add_object(unsigned int object, const Vector& position);
	// The objects with a point between 'min' and 'max' (-1: the first / the
	// last point; min > max: outside them) of a type in 'type' (-1: any).
	void collect(VectorSet<PatrolPathObject>& targets, int min, int max, unsigned int type);
	// The indices of the points near 'object'.
	void get_object_points(const unsigned int& object, std::vector<int>& indices);
	// The segments (index, index + 1) of the path that 'zone' makes; false if
	// the zone is not on the path.
	bool get_zone_segments(unsigned int zone, std::vector<std::pair<unsigned int, unsigned int>>& segments);
	// The zones of the path; their number.
	int get_zones(std::vector<unsigned int>& zones);

	VectorSet<PatrolPathObject> objects;
	ID_String path;						// the path label's id
	std::vector<Vector> points;
	std::map<unsigned int, std::vector<unsigned int>> zones;	// a zone and its segments
	SystemInfo* system;
	bool loop;							// the last point is the first
	bool mission_eligible;				// the first zone's "mission_eligible"
	unsigned int usage;					// the first zone's "usage": 0x10 trade (one way), 1 patrol
};

// A "density_restriction" of a zone: the most ships of a ship class.
struct EncounterDensity
{
	int most;
	ID_String ship_class;
};

// What a zone spawns (SystemZone::population).
struct ZonePopulation
{
	ZonePopulation();

	// A key of the zone's section ("encounter" with its "faction" lines,
	// "density_restriction" ...); false if it is not one of them.
	bool read(INI_Reader& ini, SystemInfo* system, SystemZone* zone);
	// Updates the encounters (the ones that run out are removed), spawns the
	// forced formations, then - when check_spawn says so - one encounter
	// picked by weight; the number of ships.
	int spawn(SpawnLocation& spawn, const float& time, const float& scale, const unsigned int& density);
	// The chance of a spawn from the ships near the position and the density.
	bool check_spawn(const Transform& position, const float& scale, const unsigned int& density);
	// As spawn, then encounters picked by weight until 'most' ships are
	// spawned.
	int spawn_ships(SpawnLocation& spawn, const float& time, const unsigned int& most);
	unsigned int get_density() const;
	// Whether every encounter is up to date (stored in 'active').
	bool update_encounters();

	unsigned int density;				// "density"
	float repop_time;					// "repop_time" (10)
	bool active;						// the encounters are running
	bool populated;						// the section had a key of read
	float tradelane_attack;				// "tradelane_attack" / 100
	std::list<EncounterDensity> density_restrictions;	// "density_restriction"
	float unknown1C;					// 3
	weighted_vector<Encounter> encounters;	// "encounter": the encounter and its weight
	float unknown30;					// -1
	bool population_additive;			// "population_additive" (true)
	int max_battle_size;				// "max_battle_size"
	float relief_time;					// "relief_time" (15)
	SystemInfo* system;
};

// A ring of a trade lane.
struct TradeLaneRing
{
	TradeLaneRing() : ring(0), reputation(static_cast<unsigned int>(-1))
	{
	}

	TradeLaneRing(unsigned int id, const Vector& pos, const Transform& orient,
		unsigned int rep = static_cast<unsigned int>(-1)) : ring(id), position(pos), transform(orient), reputation(rep)
	{
	}

	unsigned int ring;					// the ring's space object
	Vector position;
	Transform transform;
	unsigned int reputation;			// the ring's "reputation" group (-1)
};

// A zone of a system file.
struct SystemZone
{
	SystemZone(unsigned int id, SystemInfo* system) : zone(id), system(system), path(nullptr), unpopulated(true),
		trade_lane(false), lawful_missions(false), unlawful_missions(false), type(1)
	{
	}

	// The keys of the zone's section into the zone and its path point; with
	// 'full' the population keys too. Whether the zone is worth keeping.
	bool read(INI_Reader& ini, SystemPathLabel& point, bool full);
	// The zone's population (pub::Zone::GetPopulation).
	const weighted_vector<unsigned int>* get_population() const;
	// The zone's trade lane attack weight: 0 when the zone is unpopulated.
	float get_attack_weight() const;
	// The two ends of the zone's axis: the position +/- half the size's y
	// along the orientation; true.
	bool get_ends(Vector& start, Vector& end);

	float get_radius() const
	{
		return pub::Zone::GetRadius(zone);
	}

	void set_path(SystemPatrolPath* path);
	PatrolPath* get_path() const;

	unsigned int zone;
	ID_String nickname;					// "nickname"
	SystemInfo* system;
	SystemPatrolPath* path;				// the zone's patrol path
	bool unpopulated;					// no population and no path point: nothing spawns there (true until read with 'full')
	bool trade_lane;					// a "Tradelane" nickname, box shape, x and y of the size below a tenth of z
	bool lawful_missions;				// a mission zone for lawful factions ("vignette" nickname, "mission_type" lawful)
	bool unlawful_missions;				// ... for unlawful factions ("mission_type" unlawful)
	unsigned int type;					// "vignette_type": 1 open, 2 field, 4 exclusion
	ZonePopulation population;
};

// Reads the zones of a system file into the system's zone list and their
// path points (pub::System::EnumerateZones).
struct SystemZoneReader : public pub::System::ZoneEnumerator
{
	SystemZoneReader(SystemInfo* system, bool full, std::vector<SystemZone>* zones, std::vector<SystemPathLabel>* points)
		: system(system), full(full), zones(zones), points(points)
	{
	}

	virtual void zone(const unsigned int& id, INI_Reader& ini);

	SystemInfo* system;
	bool full;							// the population keys are read too
	std::vector<SystemZone>* zones;
	std::vector<SystemPathLabel>* points;	// null: the points are not collected
};

// The rings of a trade lane.
struct TradeLaneRings : public std::vector<TradeLaneRing>
{
	// The same lane: both have rings and their first rings are the same object.
	bool operator==(const TradeLaneRings& other) const;
};

typedef VectorSet<TradeLaneRings> TradeLaneRingsList;

// A ring of a trade lane as an attack target: its index in the lane and the
// zones around it an attack can come from, by weight.
struct TradeLaneTarget
{
	int ring;
	weighted_vector<SystemZone*> zones;
};

// A trade lane of a system.
struct TradeLane
{
	TradeLane() : forward_time(-1.0f), backward_time(-1.0f), attack_chance(0.0f), attack_time(0.0f)
	{
	}

	// The ring 'ring' of the lane, or rings.end().
	std::vector<TradeLaneRing>::iterator find_ring(const unsigned int& ring)
	{
		for (std::vector<TradeLaneRing>::iterator it = rings.begin(); it != rings.end(); ++it)
		{
			if (it->ring == ring)
			{
				return it;
			}
		}
		return rings.end();
	}

	TradeLaneRings rings;				// in the lane's order
	Vector start;						// the first ring's position
	Vector end;							// the last ring's
	Transform orientation;				// the first ring's
	std::vector<unsigned int> forward;	// the ships flying towards the last ring
	std::vector<unsigned int> backward;	// ... towards the first ring
	float forward_time;					// the game time a ship left 'forward' (-1: never)
	float backward_time;				// ... 'backward'
	float attack_chance;				// the largest weight of the targets
	float attack_time;					// the game time of the last attack check
	weighted_vector<TradeLaneTarget> targets;	// the rings an attack can start at, by weight
};

// A zone's "path_label" entry.
struct SystemPathLabel
{
	SystemPathLabel() : zone(0), usage(0), mission_eligible(false)
	{
	}

	// The two ends of the zone along its axis.
	struct Ends
	{
		Vector start;
		Vector end;
	};

	unsigned int zone;
	ID_String label;					// "path_label" 0 (the sort key)
	VectorSet<unsigned int> indices;	// "path_label" 1 ...
	Ends ends;
	unsigned int usage;					// "usage": 0x10 trade, 1 patrol, or'ed
	bool mission_eligible;
};

// The order of the path labels: by the label's id.
struct SystemPathLabelLess
{
	bool operator()(const SystemPathLabel& a, const SystemPathLabel& b) const
	{
		return a.label.id < b.label.id;
	}
};

// What the content keeps of a star system: its NPC objects and ships, the
// solars it spawned, the players in it, its zones, patrol paths and trade
// lanes. GetSystemInfo finds it.
class SystemInfo : public CommReferrable
{
public:
	SystemInfo(const unsigned int& id);
	~SystemInfo();

	// The objects around 'position' a ship of 'classes' could dock with, not
	// 'exclude' (their number) / one of them at random (0 if none).
	int collect_dock_targets(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& affiliation,
		const unsigned int& exclude, const Vector& position, float radius, const unsigned int& type,
		std::vector<unsigned int>& targets);
	unsigned int pick_dock_target(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& affiliation,
		const unsigned int& exclude, const Vector& position, float radius, const unsigned int& type);
	// One of the objects of a target table whose squared distance from
	// 'exclude' is at least 'min_distance' (0 if none; 'this' is not used).
	unsigned int pick_target(VectorSet<unsigned int>& classes, const int& rep, const unsigned int& affiliation,
		const unsigned int& exclude, NpcTargetTable& table, int min, int max, float min_distance, const unsigned int& type);

	// A voice line (SendNpcComm).
	int send_comm(unsigned int sender, unsigned int receiver, unsigned int line, unsigned int voice, unsigned int,
		const Costume* costume, float delay);
	void cancel_comm(unsigned int sender, unsigned int, unsigned int comm);

	void add_player(MPlayer* player);
	void despawn_all();
	void remove_player(MPlayer* player);
	void player_changed(MPlayer* player);
	SystemZone* find_zone(unsigned int zone);
	SystemZone* find_smallest_zone(const Vector& position);

	// A player's ship within 'radius' of 'position' ('nearest': the smallest
	// squared distance of the others; -1 if there is none or one is within the
	// radius).
	bool is_near_player(const Vector& position, const float& radius, float& nearest);
	void get_players_near(const Vector& position, const float& radius, std::vector<MPlayer*>& nearby);
	bool is_seen_by_player(const Vector& position, const float& range, const float& angle);
	bool is_near_player_lane_end(const Vector& position, const float& radius);
	bool is_near_player_lane(const Vector& position, const float& radius);

	int create_ship(const NpcShipInfo& info, unsigned int queue, NpcShip** ship);
	int create_ships(const std::list<NpcShipInfo>& infos, unsigned int queue, std::list<NpcShip*>* created);
	void jump_in(NpcShip* ship, unsigned int gate);
	// Destroys the solars the system spawned.
	void destroy_solars();

	// The object of a ship id: the players' ships first, then the NPC ships;
	// null if none.
	NpcDirectives* find_ship(unsigned int id);
	NpcShip* find_npc_ship(unsigned int id);
	NpcShip* find_npc_ship(const TString<48>& nickname);
	// The NPC object of an id (the ships, then the NPC objects), or null.
	ObjDistance* find_object(unsigned int id);
	// The id of the object of a nickname in the system ("Player": the ship of
	// the mission's player, in single player the first player's; 0 if none).
	unsigned int find_object_id(const TString<48>& nickname, unsigned int mission);
	void set_ships_voices(bool clear);	// the NPC ships' voice lines on (true: no threat to the player) / off

	// How fast an NPC ship nobody sees despawns (-1: not now).
	float get_despawn_rate(NpcShip* ship);
	void despawn_far_solars(float);
	void update_ships(float delta);
	void remove_ship(unsigned int id, bool destroy);
	void add_ship(NpcShip* ship);
	void add_solar(unsigned int solar);
	void remove_solar(unsigned int solar);
	// Adds a solar to far_solars if it is not there, or takes it out.
	void set_far_solar(unsigned int solar, bool add);
	// Whether a player's ship targets 'ship' (single player only).
	bool is_player_target(unsigned int ship);

	// The ids the attitudes leave alone in single player ('solars').
	std::vector<unsigned int>& get_solars();
	std::vector<MPlayer*>& get_players();
	// The system's objects are loaded (a counted use) / the use ends (the
	// last one unloads them).
	void load(bool);
	void unload();
	// The trade lane of a ring (false, and 'lane' null, if the ring is not
	// known).
	bool find_trade_lane(const unsigned int& ring, TradeLane*& lane);
	// A ship enters a trade lane at a ring, in a direction (1: towards the
	// lane's last ring, -1: towards its first) / leaves the trade lanes (ring
	// 0: any).
	void enter_trade_lane(const unsigned int& ring, const int& direction, const unsigned int& ship);
	void leave_trade_lane(const unsigned int& ship, const unsigned int& ring);
	// The rings of the trade lane of a ring (false if the ring is not known).
	bool get_trade_lane(const unsigned int& ring, std::vector<TradeLaneRing>& rings);
	// The trade lanes within 'radius' of 'pos'.
	void find_lanes(const Vector& pos, float radius, VectorSet<const SystemLane*>& lanes);
	std::vector<TradeLane>& get_trade_lanes();

	void read_objects(INI_Reader& ini);
	void load(INI_Reader* ini, bool full);
	void activate();
	void deactivate();
	// The ring lists of the trade lanes within 'radius' of 'pos' (-1: all).
	void find_lane_rings(const Vector& pos, float radius, TradeLaneRingsList& lanes);
	// The patrol paths of the zones' path points / the trade lanes of the
	// rings; their number.
	int build_paths(std::vector<SystemPathLabel>& points);
	int build_trade_lanes(std::map<unsigned int, TradeLaneRingInfo>& rings);

	// The system's trade lanes from its rings; their number.
	int load_trade_lanes();
	// The zones an attack on a ring can come from.
	void find_attack_zones(const unsigned int& ring, const Vector& position, const unsigned int& affiliation,
		TradeLaneTarget& target);
	// The direction from one ring to another (1: towards the lane's last ring,
	// -1: the other way, 0: a ring id is 0 or not known).
	int get_lane_direction(const unsigned int& from, const unsigned int& to);
	// The distance to the nearest ship flying a lane in a direction (negative
	// behind; false if there is none).
	bool get_nearest_lane_ship(const int& direction, const unsigned int& ring, const Vector& position, float& distance);
	// The time since a ship left a lane in a direction (-1: never).
	float get_lane_idle_time(const int& direction, const unsigned int& ring);
	// The trade lane attack on a player's ship that enters a lane.
	void attack_trade_lane(PlayerShip* ship, const int& direction, int index, TradeLane*& lane);
	// The zone encounter of an id.
	void get_zone_encounter(unsigned int id, Encounter& encounter);

	// The lane of a ring, or null.
	TradeLane* find_lane(const unsigned int& ring)
	{
		std::map<unsigned int, TradeLane*>::iterator it = lane_index.find(ring);
		return it != lane_index.end() ? it->second : nullptr;
	}

	unsigned int get_id() const
	{
		return system_id;
	}

	// The [DynSysInfo] section of a saved game: nothing is read.
	void load_dyn(INI_Reader& ini)
	{
	}

	unsigned int system_id;				// the system
	int use_count;						// the uses of the system's data (load / unload)
	std::vector<SystemPatrolPath> patrol_paths;
	std::vector<SystemZone> zone_list;
	std::map<unsigned int, SystemZone*> zones;	// into zone_list
	unsigned int local_faction;					// "local_faction" of the system file
	std::vector<NpcPersonality> objects;	// the "Object" blocks
	std::vector<unsigned int> solars;	// spawned; their reputations are freed
	std::vector<unsigned int> far_solars;	// destroyed when no player is near
	VectorSet<MPlayer*> players;
	std::map<unsigned int, Vector> unknown0C8;
	std::list<NpcShip*> ships;
	std::vector<TradeLane> lanes;
	std::map<unsigned int, TradeLane*> lane_index;	// the lane of each ring
	std::vector<SystemConnection> connections;	// the jump gates / holes
	bool rpop_solar_detection;			// "rpop_solar_detection" of [SystemInfo] (true)
	SystemEncounters* encounter_params;	// the [EncounterParameters] of the system file while load reads them
};

#endif // NPCCLASSES_H
