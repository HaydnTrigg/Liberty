#pragma once

#ifndef FLNETTYPES_H
#define FLNETTYPES_H

#include <float.h>

#include <list>
#include <string>
#include <vector>

#include <x86math/3dMath.h>		// Vector, Quaternion

#include <Common/CHARACTER_ID.h>
#include <Common/CollisionGroupDesc.h>
#include <Common/Costume.h>
#include <Common/DamageList.h>
#include <Common/EquipDescList.h>
#include <Common/EquipDescVector.h>
#include <Common/FmtStr.h>
#include <Common/MetaList.h>

/*
 * FLNetTypes.h
 *
 * The structures the server interface (IServer, <Server/IServer.h>) and the
 * client interface (IClient, <Server/IClient.h>) pass by reference, and the
 * ids of chat.
 *
 * Server.dll fills the IClient ones, the network transports (RPCLocal.dll,
 * RemoteServer.dll, RemoteClient.dll) turn them into packets and back, and
 * the client (Freelancer.exe) reads them; the other direction likewise.
 * Arrays behind pointer members belong to the module that filled the
 * structure.
 *
 * Member names follow what the server stores in them; unknownXX (XX = the
 * offset) where nothing tells.
 */

//-----------------------------------------------------------------------------
// Chat
//-----------------------------------------------------------------------------

/*
 * The sender or receiver of a chat message: a player (its client id), the
 * server console, or one of the channels below. It is passed by value as one
 * 32 bit number and compares as one.
 */
struct CHAT_ID
{
	CHAT_ID() : id(0), channel(false), unknown03(0)
	{
	}

	// A player: the low word of its client id.
	CHAT_ID(unsigned int client) : id(static_cast<unsigned short>(client)), channel(false), unknown03(0)
	{
	}

	CHAT_ID(unsigned short number, bool is_channel) : id(number), channel(is_channel), unknown03(0)
	{
	}

	bool operator==(const CHAT_ID& other) const
	{
		return value() == other.value();
	}

	bool operator!=(const CHAT_ID& other) const
	{
		return value() != other.value();
	}

	unsigned int value() const
	{
		return id | (static_cast<unsigned int>(channel) << 16) | (static_cast<unsigned int>(unknown03) << 24);
	}

	unsigned short id;
	bool channel;			// id is a channel, not a client
	unsigned char unknown03;
};

// The special senders / receivers.
inline const CHAT_ID CHATID_CONSOLE(0, false);
inline const CHAT_ID CHATID_UNIVERSE(0, true);
inline const CHAT_ID CHATID_SYSTEM(1, true);
inline const CHAT_ID CHATID_LOCAL(2, true);
inline const CHAT_ID CHATID_GROUP(3, true);
inline const CHAT_ID CHATID_GROUP_CONTROL(4, true);

//-----------------------------------------------------------------------------
// IServer arguments (the client's requests)
//-----------------------------------------------------------------------------

struct XFireWeaponInfo
{
	XFireWeaponInfo() : object(0), target(FLT_MAX, FLT_MAX, FLT_MAX)
	{
	}

	unsigned int object;
	Vector target;
	std::vector<unsigned short> hpIds;		// the guns that fire
};

// Where one other member of the player's group is (REQUEST_GROUP_POSITIONS).
struct GroupPosition
{
	Vector position = Vector(0.0f, 0.0f, 0.0f);	// its ship (zero: in no system, or docked)
	unsigned int base = 0;							// the base it is docked at (0: in space)
	unsigned int system = 0;
	int reputation = 0;
};

// An object the player has seen or been to, and how (SET_VISITED_STATE; the
// server also notes new visits with it).
struct VisitEntry
{
	unsigned int id = 0;
	unsigned char flags = 0;
};

// A point of a best path (REQUEST_BEST_PATH): the jump gate / hole or dock
// target there (0: a point in space).
struct BestPathWaypoint
{
	Vector position = Vector(0.0f, 0.0f, 0.0f);
	unsigned int object = 0;
	unsigned int system = 0;
};

// A best path (REQUEST_BEST_PATH). The client asks with the two ends of the
// path as the waypoints and its reputation as the id; the server answers
// with the path found (the last waypoint the destination) and the id.
struct BestPath
{
	unsigned int id = 0;
	bool failed = false;						// no path found
	std::vector<BestPathWaypoint> waypoints;
};

// The mission log (SET_MISSION_LOG), newest entry first. The server sends the
// player's whole log (type 1); the client in single player sends what changed
// in it: type 0 empties the server's copy, type 1 puts the entries at its head
// (the last one first). The client ignores the type.
struct MissionLogData
{
	int type = 0;
	std::list<FmtStr> entries;
};

struct XTractorObjects
{
	unsigned int ship;
	unsigned short unknown04;
	std::vector<unsigned int> objects;
};

struct XActivateEquip
{
	unsigned int ship;
	unsigned short id;
	bool activate;
};

struct XActivateCruise
{
	unsigned int ship;
	bool activate;
	bool unknown05;
};

struct XActivateThrusters
{
	unsigned int ship;
	bool activate;
};

struct XGoTradelane
{
	unsigned int ship;
	unsigned int ring1;
	unsigned int ring2;
	bool instant;		// go_tradelane's bool: the lane starts the ship at full speed
};

struct XSetTarget
{
	unsigned int ship;
	unsigned short slot;
	unsigned int target;
	unsigned short subObjID;
};

struct XJettisonCargo
{
	unsigned int ship;
	unsigned short slot;
	unsigned int count;
};

struct XSetManeuver
{
	unsigned int unknown00;
	unsigned int unknown04;
	unsigned int unknown08;
};

struct SGFGoodBuyInfo
{
	unsigned int unknown00;
	unsigned int unknown04;
	unsigned int unknown08;
	unsigned int unknown0C;
};

struct SGFGoodSellInfo
{
	unsigned int unknown00;
	unsigned int unknown04;
	unsigned int unknown08;
};

struct SGFGoodVaporizedInfo
{
	unsigned int unknown00;
	unsigned int unknown04;
	unsigned int unknown08;
};

struct SSPMunitionCollisionInfo
{
	unsigned int unknown00;
	unsigned int unknown04;
	unsigned int unknown08;
	unsigned short unknown0C;
	Vector pos;
};

struct SSPBadLandsObjCollisionInfo
{
	unsigned int unknown00;
	unsigned int unknown04;
	unsigned short unknown08;
};

struct SSPObjCollisionInfo
{
	unsigned int unknown00;
	unsigned int unknown04;			// the packet carries the low word
	unsigned int unknown08;
	unsigned short unknown0C;
	float unknown10;
};

struct SSPUseItem
{
	unsigned int unknown00;
	unsigned short unknown04;
	unsigned short unknown06;
};

// IServer::Login, and the longer form FLPACKET_CLIENT_LOGIN carries.
struct SLoginInfo
{
	unsigned short account[80];
	unsigned short unknownA0[16];
	bool unknownC0;
};

struct SLoginData
{
	unsigned short account[256];
	unsigned short unknown200[256];
	bool unknown400;
};

// IServer::CreateNewCharacter, and the longer form the older transports
// (RPCLocal.dll, RemoteServer.dll) put into FLPACKET_CLIENT_CREATENEWCHAR.
struct SCreateCharacterInfo
{
	unsigned short name[24];
	unsigned int nickName;
	unsigned int base;
	unsigned int package;
	unsigned int pilot;
};

struct SCreateCharacterData
{
	unsigned short name[64];
	unsigned int nickName;
	unsigned int base;
	unsigned int package;
	unsigned int pilot;
};

// Position update of an object: what IServer::SPObjUpdate takes, and the
// single precision form the server passes on to the clients.
struct SSPObjUpdateInfo
{
	unsigned int objID;
	Quaternion dir;
	Vector pos;
	double timestamp;
	float throttle;
	char state;
};

struct SSPObjUpdateInfoSimple
{
	unsigned int objID;
	Quaternion dir;
	Vector pos;
	float timestamp;
	float throttle;
	char state;
};

//-----------------------------------------------------------------------------
// IClient arguments (what the server tells a client)
//-----------------------------------------------------------------------------

struct FLPACKET_LOGINRESPONSE
{
	unsigned char unknown00;
};

struct FLPACKET_ITEMTRACTORED
{
	FLPACKET_ITEMTRACTORED() : loot(0), ship(0), tractor(SUBOBJ_ID_NONE), count(0)
	{
	}

	unsigned int loot;
	unsigned int ship;
	unsigned short tractor;
	unsigned short count;
};

struct FLPACKET_USEITEM
{
	unsigned int unknown00;
	unsigned short unknown04;
	unsigned short unknown06;
};

struct FLPACKET_ADJUSTATTITUDE
{
	unsigned int unknown00;
	float unknown04;
};

struct FLPACKET_DESTROYOBJECT
{
	FLPACKET_DESTROYOBJECT() : unknown00(0), unknown04(0)
	{
	}

	unsigned int unknown00;
	unsigned int unknown04;
};

// One animation of a solar that is running (CEqObj::get_activate_state).
struct FLPACKET_ACTIVATEOBJECT
{
	unsigned int id;
	bool active;
	unsigned int index;
};

// The answer to a character selection: refused (the character is not the
// account's, or another client plays it), or accepted with the character's
// reputation and the game time.
struct FLPACKET_CHARSELECTVERIFIED
{
	unsigned int unknown00;
	double unknown08;
	bool accepted;
};

struct FLPACKET_EXPLODEASTEROIDMINE
{
	unsigned int id;			// the asteroid
	Vector position;
};

struct FLPACKET_SYSTEM_SWITCH_OUT
{
	unsigned int unknown00;
	unsigned int unknown04;
};

struct FLPACKET_SYSTEM_SWITCH_IN
{
	unsigned int unknown00;
	unsigned int unknown04;
	Vector unknown08;
	Quaternion unknown14;
};

struct FLPACKET_LAND
{
	unsigned int unknown00;
	unsigned int unknown04;
	unsigned int unknown08;
};

struct FLPACKET_LAUNCH
{
	unsigned int unknown00;
	unsigned int unknown04;
	unsigned int unknown08;
	Quaternion unknown0C;
	Vector unknown1C;
};

struct FLPACKET_SETMISSIONOBJECTIVESTATE
{
	unsigned int unknown00;
	unsigned char unknown04;
	unsigned int unknown08;			// the packet carries the low word
};

struct FLPACKET_CFGINTERFACENOTIFICATION
{
	unsigned int unknown00;
	unsigned int unknown04;
	unsigned char unknown08;
};

struct FLPACKET_REPAIROBJECT
{
	unsigned int unknown00;
	unsigned short unknown04;
	unsigned int unknown08;
};

// A mine or a countermeasure (the two packets carry the same).
struct FLPACKET_CREATEMINE
{
	FLPACKET_CREATEMINE() : id(0), archID(0), ownerID(0), launcherID(SUBOBJ_ID_NONE), position(0.0f, 0.0f, 0.0f),
		velocity(0.0f, 0.0f, 0.0f), angularVelocity(0.0f, 0.0f, 0.0f), unknown44(0)
	{
	}

	unsigned int id;
	unsigned int archID;
	unsigned int ownerID;			// the object that dropped it
	unsigned short launcherID;
	Vector position;
	Quaternion orientation;
	Vector velocity;
	Vector angularVelocity;
	unsigned int unknown44;
};

typedef FLPACKET_CREATEMINE FLPACKET_CREATECOUNTER;

struct FLPACKET_CREATEGUIDED
{
	unsigned int id;
	Vector position;
	Quaternion orientation;
	unsigned int targetID;
	unsigned short targetSubObj;
	unsigned int archID;
	unsigned int unknown2C;
	unsigned int ownerID;
	unsigned short launcherID;
};

struct FLPACKET_SETCAMERA
{
	Vector unknown00;
	Quaternion unknown0C;
	float unknown1C;
	float unknown20;
};

struct FLPACKET_BURNFUSE
{
	FLPACKET_BURNFUSE() : unknown00(0), unknown04(0), unknown08(0), unknown0C(SUBOBJ_ID_NONE), unknown10(0.0f), unknown14(-1.0f), unknown18(1)
	{
	}

	unsigned int unknown00;
	unsigned int unknown04;
	unsigned int unknown08;
	unsigned short unknown0C;
	float unknown10;
	float unknown14;
	unsigned char unknown18;
};

// One piece of loot of FLPACKET_CREATELOOT.
struct FLPACKET_CREATELOOT_ITEM
{
	FLPACKET_CREATELOOT_ITEM() : id(0), contentsArchID(0), contentsHitPts(0), units(0), archID(0),
		hitPts(0), name(0), unknown44(true), temporary(false), flagged(false)
	{
	}

	unsigned int id;
	unsigned int contentsArchID;
	float contentsHitPts;
	unsigned int units;
	unsigned int archID;			// the crate
	float hitPts;
	unsigned int name;				// the loot's own name, if not that of its contents
	Vector position;
	Quaternion orientation;
	Vector velocity;
	bool unknown44;
	bool temporary;					// CLoot::is_loot_temporary
	bool flagged;					// flagged for the client it is sent to
};

struct FLPACKET_CREATELOOT
{
	FLPACKET_CREATELOOT() : flagged(false), temporary(false), items(nullptr), count(0)
	{
	}

	unsigned int ownerID;			// the object the loot comes from
	unsigned int unknown04;
	bool flagged;
	bool temporary;
	FLPACKET_CREATELOOT_ITEM* items;
	unsigned char count;
};

// An attitude: a group and the feeling towards it.
struct FLPACKET_REPRELATION
{
	unsigned int group;
	float feeling;
};

// The ships of one archetype a player killed (REQUEST_PLAYER_STATS).
struct ShipTypeKills
{
	unsigned int type = 0;					// the ship archetype
	int count = 0;
};

// A player's statistics (REQUEST_PLAYER_STATS): his mission record, what he
// visited and killed, his rank and worth, and his feelings towards the
// groups.
struct PlayerStats
{
	int missionsCompleted = 0;
	int missionsAborted = 0;
	int missionsFailed = 0;
	float cashEarned = 0.0f;
	float timePlayed = 0.0f;				// seconds
	int systemsVisited = 0;
	int basesVisited = 0;
	int holesVisited = 0;
	int rank = 0;
	int worth = 0;							// cash and assets
	int moneyToNextRank = 0;				// 0x7FFFFFFF: none (the highest rank)
	std::vector<ShipTypeKills> kills;
	std::vector<FLPACKET_REPRELATION> feelings;
};

struct FLPACKET_SETREPUTATION
{
	FLPACKET_SETREPUTATION()
	{
		relations = nullptr;
		relationCount = 0;
		name[0] = 0;
	}

	int vibe;						// the reputation instance
	float attitude;
	unsigned int affiliation;
	unsigned int rank;
	FLPACKET_REPRELATION* relations;
	unsigned char relationCount;
	FmtStr firstName;
	FmtStr secondName;
	unsigned short name[24];		// (the length is not known)
};

struct FLPACKET_SETGROUPFEELINGS
{
	char name[16];
	FLPACKET_REPRELATION* relations;
	unsigned char relationCount;
};

// An AI directive for a ship (pub::AI::SubmitDirective). The meaning of the
// members depends on the kind; the comments name the directives that use
// them.
struct FLPACKET_SETDIRECTIVE
{
	FLPACKET_SETDIRECTIVE() : unknown04(0), unknown08(0), unknown0C(0), unknown10(0), unknown14(0), unknown18(-1),
		unknown1C(0), unknown20(0), unknown24(0), unknown28(0), unknown2C(0), unknown30(0, 0, 0), unknown3C(0),
		unknown40(3), unknown44(0, 0, 0), unknown50(0), unknown54(0, 0, 0), unknown60(0, 0, 0), unknown6C(0, 0, 0),
		unknown78(0, 0, 0), unknown84(0), unknown88(0), unknown8C(0), unknown8D(0), unknown8E(0), unknown8F(0),
		unknown90(0)
	{
	}

	unsigned int kind;				// 0 cancel, 1 delay, 2 dock, 3 follow, 4 goto, 5 idle
	unsigned int unknown04;
	unsigned char unknown08;		// dock
	float unknown0C;				// delay: the time
	unsigned int unknown10;			// dock: the object to dock with
	unsigned int unknown14;			// dock
	int unknown18;					// dock
	unsigned int unknown1C;			// dock, goto
	float unknown20;				// dock, goto
	float unknown24;				// dock, goto
	unsigned int unknown28;			// follow: the object to follow
	float unknown2C;				// follow: the distance
	Vector unknown30;				// follow: the offset
	float unknown3C;				// follow
	unsigned int unknown40;			// goto: the kind of target
	Vector unknown44;				// goto: the position
	unsigned int unknown50;			// goto: the target object
	Vector unknown54;				// goto: the four points of the spline
	Vector unknown60;
	Vector unknown6C;
	Vector unknown78;
	float unknown84;				// goto: the range
	float unknown88;				// goto: the thrust
	unsigned char unknown8C;		// goto: four flags
	unsigned char unknown8D;
	unsigned char unknown8E;
	unsigned char unknown8F;
	unsigned char unknown90;
};

struct FLPACKET_REQUESTSPACESCRIPT
{
	unsigned int unknown000;
	char script[260];
	Vector unknown108;
	int unknown114;					// 1 or 2
};

struct FLPACKET_REPLACEMISSIONOBJECTIVE
{
	unsigned int unknown00;
	FmtStr text;
	unsigned int unknown1C;
	unsigned char unknown20;
};

struct FLPACKET_SETMISSIONMESSAGE
{
	FmtStr text;
	unsigned int unknown18;
};

struct FLPACKET_MISSIONOBJECTIVE
{
	FmtStr text;
	unsigned int unknown18;
};

struct FLPACKET_SETMISSIONOBJECTIVES
{
	unsigned int unknown00;
	FLPACKET_MISSIONOBJECTIVE* objectives;
	unsigned int objectiveCount;
	FmtStr unknown0C;
	FmtStr unknown24;
	unsigned char unknown3C;
};

/*
 * What a client needs to create a ship or a solar (FLPACKET_SERVER_CREATESHIP
 * / _CREATESOLAR). The receiving side keeps one object and Clear()s it for
 * the next packet.
 */
struct CEqObjCreateInfo
{
	CEqObjCreateInfo() : id(0), archID(0), base(0), vibe(-1), voiceID(0), hitPts(-1), unknown6C(0), flagged(false)
	{
	}

	~CEqObjCreateInfo()
	{
	}

	// Empties the object for the next use.
	virtual void Clear()
	{
		id = 0;
		archID = 0;
		base = 0;
		vibe = -1;
		voiceID = 0;
		unknown6C = 0;
		flagged = false;
		equipment.equip.clear();
		collisionGroups.clear();
		damage.damageEntries.clear();
	}

	unsigned int id;
	unsigned int archID;
	unsigned int base;				// CEqObj::get_base
	int vibe;						// the reputation instance
	Costume costume;
	unsigned int voiceID;
	Vector pos;
	Quaternion orientation;
	int hitPts;
	unsigned int unknown6C;
	EquipDescVector equipment;
	CollisionGroupList collisionGroups;
	DamageList damage;
	bool flagged;					// flagged for the client it is sent to
};

struct CShipCreateInfo : public CEqObjCreateInfo
{
	CShipCreateInfo() : ownerPlayer(0), groupName(0), rank(0), throttle(0), playerVibe(-1), groupID(0), usingTradelane(false)
	{
	}

	virtual void Clear()
	{
		CEqObjCreateInfo::Clear();
		ownerPlayer = 0;
		groupName = 0;
		rank = 0;
		throttle = 0;
		playerVibe = -1;
		groupID = 0;
		usingTradelane = false;
	}

	unsigned int ownerPlayer;		// the client that flies it, 0 if none
	unsigned int groupName;
	unsigned int rank;
	Vector velocity;
	Vector angularVelocity;
	float throttle;
	int playerVibe;					// the reputation instance of the player it is sent to
	unsigned int groupID;			// the player group
	bool usingTradelane;
};

struct CSolarCreateInfo : public CEqObjCreateInfo
{
	CSolarCreateInfo() : dynamic(false), destructible(false), unknownB0(-1)
	{
	}

	bool dynamic;					// CSolar::is_dynamic
	bool destructible;				// CSolar::is_destructible
	int unknownB0;
};

/*
 * The characters of an account, for the character selection screen
 * (FLPACKET_SERVER_CHARACTERINFO). The list owns its characters.
 */
class CCharacterSet
{
public:
	struct CharacterInfo;
};

struct CCharacterSet::CharacterInfo
{
	CharacterInfo() : unknown200(false), unknown201(false), inUse(false), unknown224(0), unknown228(0), unknown22C(0), unknown230(0),
		unknown234(0), unknown238(0), unknown23C(0), unknown240(0), unknown244(0), unknown260(0), unknown264(0),
		unknown268(0), unknown26C(0), unknown270(0)
	{
	}

	CHARACTER_ID id;
	bool unknown200;
	bool unknown201;
	bool inUse;								// another client of the account plays it: shown, not chosen
	std::wstring name;
	std::wstring description;
	unsigned int unknown224;
	unsigned int unknown228;
	unsigned int unknown22C;
	unsigned int unknown230;
	unsigned int unknown234;
	unsigned int unknown238;
	unsigned int unknown23C;
	unsigned int unknown240;
	float unknown244;
	EquipDescList equipment;
	CollisionGroupList collisionGroups;
	unsigned int unknown260;
	unsigned int unknown264;
	unsigned int unknown268;
	unsigned int unknown26C;
	unsigned int unknown270;
	Costume costume;
	Costume commCostume;
};

struct FLPACKET_CHARACTERINFO
{
	OwnerList<CCharacterSet::CharacterInfo> characters;
	unsigned int unknown14;
};

#endif // FLNETTYPES_H
