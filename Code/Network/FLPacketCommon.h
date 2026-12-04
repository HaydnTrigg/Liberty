#pragma once

#ifndef FLPACKETCOMMON_H
#define FLPACKETCOMMON_H

#include <float.h>

#include <vector>

#include <Common/CollisionGroupDesc.h>
#include <Server/FLNetTypes.h>

#include "DAPacket.h"
#include "PacketMath.h"

/*
 * FLPacketCommon.h
 *
 * The packets that travel either way (FLPACKET_COMMON_*), and the shapes
 * that packet types of all three directions share.
 *
 * One class per packet type. A member is named after the field of the X... /
 * S... / FLPACKET_... structure it carries where the stubs that fill the
 * packet show the correspondence. The comment on a class gives its wire
 * format when it is not the order of the members.
 *
 * Containers that hold what an interface structure holds have that
 * structure's container type, so that the stubs and handlers can assign them
 * as they are.
 */

constexpr unsigned int FLPACKET_COMMON_UPDATEOBJECT = MakePacketType(PACKET_COMMON, 0x01);
constexpr unsigned int FLPACKET_COMMON_FIREWEAPON = MakePacketType(PACKET_COMMON, 0x02);
constexpr unsigned int FLPACKET_COMMON_SETTARGET = MakePacketType(PACKET_COMMON, 0x04);
constexpr unsigned int FLPACKET_COMMON_CHATMSG = MakePacketType(PACKET_COMMON, 0x05);
constexpr unsigned int FLPACKET_COMMON_ACTIVATEEQUIP = MakePacketType(PACKET_COMMON, 0x08);
constexpr unsigned int FLPACKET_COMMON_ACTIVATECRUISE = MakePacketType(PACKET_COMMON, 0x0E);
constexpr unsigned int FLPACKET_COMMON_GOTRADELANE = MakePacketType(PACKET_COMMON, 0x0F);
constexpr unsigned int FLPACKET_COMMON_STOPTRADELANE = MakePacketType(PACKET_COMMON, 0x10);
constexpr unsigned int FLPACKET_COMMON_SET_WEAPON_GROUP = MakePacketType(PACKET_COMMON, 0x11);
constexpr unsigned int FLPACKET_COMMON_PLAYER_TRADE = MakePacketType(PACKET_COMMON, 0x12);
constexpr unsigned int FLPACKET_COMMON_SET_VISITED_STATE = MakePacketType(PACKET_COMMON, 0x13);
constexpr unsigned int FLPACKET_COMMON_JETTISONCARGO = MakePacketType(PACKET_COMMON, 0x14);
constexpr unsigned int FLPACKET_COMMON_ACTIVATETHRUSTERS = MakePacketType(PACKET_COMMON, 0x15);
constexpr unsigned int FLPACKET_COMMON_REQUEST_BEST_PATH = MakePacketType(PACKET_COMMON, 0x16);
constexpr unsigned int FLPACKET_COMMON_REQUEST_GROUP_POSITIONS = MakePacketType(PACKET_COMMON, 0x17);
constexpr unsigned int FLPACKET_COMMON_REQUEST_PLAYER_STATS = MakePacketType(PACKET_COMMON, 0x18);
constexpr unsigned int FLPACKET_COMMON_SET_MISSION_LOG = MakePacketType(PACKET_COMMON, 0x19);
constexpr unsigned int FLPACKET_COMMON_REQUEST_RANK_LEVEL = MakePacketType(PACKET_COMMON, 0x1A);
constexpr unsigned int FLPACKET_COMMON_POP_UP_DIALOG = MakePacketType(PACKET_COMMON, 0x1B);
constexpr unsigned int FLPACKET_COMMON_SET_INTERFACE_STATE = MakePacketType(PACKET_COMMON, 0x1C);
constexpr unsigned int FLPACKET_COMMON_TRACTOROBJECTS = MakePacketType(PACKET_COMMON, 0x1D);

// What a packet class declares that has values of its own.
#define DECLARE_PACKET_STREAM()																			\
	int Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written) override;		\
	int UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read) override

//--------------------------------------------------------------------------//
// Shapes several packet types share
//--------------------------------------------------------------------------//

// One 32 bit value.
class CDAPValuePacket : public CDAPacket
{
public:
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
};

// Two 32 bit values.
class CDAPValuePairPacket : public CDAPacket
{
public:
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
};

// Three 32 bit values.
class CDAPValueTripletPacket : public CDAPacket
{
public:
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
};

// One float.
class CDAPFloatPacket : public CDAPacket
{
public:
	DECLARE_PACKET_STREAM();

	float unknown20 = 0.0f;
};

/*
 * The list of collision groups FLPACKET_SERVER_SETCOLLISIONGROUPS and
 * FLPACKET_CLIENT_REQCOLLISIONGROUPS consist of: its count (16 bits), and per
 * group its id (16 bits) and health (a float).
 */
class CDAPCollisionGroupList : public CDAPacket
{
public:
	DECLARE_PACKET_STREAM();

	void SetGroups(const CollisionGroupList& list)
	{
		groups = list;
	}

	CollisionGroupList& GetGroups()
	{
		return groups;
	}

	CollisionGroupList groups;
};

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_*
//--------------------------------------------------------------------------//

// The position of an object (both stubs fill one and assign it as a whole).
struct UpdateObjectData
{
	char state = 0;
	unsigned int objID = 0;
	PacketVector pos;
	PacketQuaternion dir;
	float timestamp = 0.0f;
	float throttle = 0.0f;
};

/*
 * SSPObjUpdateInfo. Wire: state, objID, pos, the orientation as four signed
 * bytes (x y z w), the throttle as a signed byte, timestamp.
 */
class CDAPUpdateObject : public CDAPacket
{
public:
	CDAPUpdateObject();
	DECLARE_PACKET_STREAM();

	UpdateObjectData data;
};

/*
 * XFireWeaponInfo. In single player the target and the hardpoint list
 * travel in full. In multiplayer a flag byte comes first (FIREWEAPON_*), and
 * each coordinate of the target travels as a signed byte (below 64, in
 * 64ths of 127), as 16 bits (below 8192) or in full; the count of the list
 * is left out when it is 1.
 */
class CDAPFireWeapon : public CDAPacket
{
public:
	CDAPFireWeapon();
	DECLARE_PACKET_STREAM();

	unsigned int object = 0;
	PacketVector target;
	std::vector<unsigned short> hpIds;
};

// XSetTarget.
class CDAPSetTarget : public CDAPacket
{
public:
	CDAPSetTarget();
	DECLARE_PACKET_STREAM();

	unsigned int ship = 0;
	unsigned int target = 0;
	unsigned short slot = 0;
	unsigned short subObjID = 0;
};

// A chat message. Wire: dataSize, the bytes, to, from.
class CDAPChatMsg : public CDAPacket
{
public:
	CDAPChatMsg();
	~CDAPChatMsg();
	DECLARE_PACKET_STREAM();

	// Takes a copy of the message.
	void SetData(const void* bytes, unsigned int size);

	CHAT_ID to;
	CHAT_ID from;
	unsigned int dataSize = 0;
	unsigned char* data = nullptr;
};

// XActivateEquip. Wire: ship, id, activate.
class CDAPActivateEquip : public CDAPacket
{
public:
	CDAPActivateEquip();
	DECLARE_PACKET_STREAM();

	unsigned int ship = 0;
	bool activate = false;
	unsigned short id = 0;
};

// XActivateCruise.
class CDAPActivateCruise : public CDAPacket
{
public:
	CDAPActivateCruise();
	DECLARE_PACKET_STREAM();

	unsigned int ship = 0;
	bool activate = false;
	bool unknown25 = false;
};

// XActivateThrusters.
class CDAPActivateThrusters : public CDAPacket
{
public:
	CDAPActivateThrusters();
	DECLARE_PACKET_STREAM();

	unsigned int ship = 0;
	bool activate = false;
};

// XGoTradelane.
class CDAPGoTradelane : public CDAPacket
{
public:
	CDAPGoTradelane();
	DECLARE_PACKET_STREAM();

	unsigned int ship = 0;
	unsigned int ring1 = 0;
	unsigned int ring2 = 0;
	bool instant = false;	// XGoTradelane::instant
};

// A ship left a trade lane.
class CDAPStopTradelane : public CDAPacket
{
public:
	CDAPStopTradelane();
	DECLARE_PACKET_STREAM();

	unsigned int ship = 0;
	unsigned int ring1 = 0;
	unsigned int ring2 = 0;
};

// The events of CDAPPlayerTrade (unknown20), named after the IServer calls
// that send them.
enum
{
	PLAYERTRADE_INITIATE = 0x01,		// InitiateTrade
	PLAYERTRADE_TERMINATE = 0x02,		// TerminateTrade
	PLAYERTRADE_SET_MONEY = 0x04,		// SetTradeMoney
	PLAYERTRADE_ADD_EQUIP = 0x08,		// AddTradeEquip
	PLAYERTRADE_DEL_EQUIP = 0x10,		// DelTradeEquip
	PLAYERTRADE_REQUEST = 0x20,			// RequestTrade
	PLAYERTRADE_ACCEPT = 0x40,			// AcceptTrade
	PLAYERTRADE_STOP_REQUEST = 0x80,	// StopTradeRequest
};

/*
 * The trade between two players: one packet type for all of its steps. The
 * event (unknown20, PLAYERTRADE_*) travels as a byte, and decides what
 * follows (see Serialize); the server adds unknown28 to some of the events.
 */
class CDAPPlayerTrade : public CDAPacket
{
public:
	CDAPPlayerTrade();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned int unknown2C = 0;
	bool unknown30 = false;
	unsigned int unknown34 = 0xFFFFFFFF;
	unsigned int unknown38 = 0;
	float unknown3C = 0.0f;
	unsigned short unknown40 = 0;
};

// XJettisonCargo.
class CDAPJettisonCargo : public CDAPacket
{
public:
	CDAPJettisonCargo();
	DECLARE_PACKET_STREAM();

	unsigned int ship = 0;
	unsigned short slot = 0;
	unsigned int count = 0;
};

// XTractorObjects. Wire: ship, unknown24, the count (16 bits), the objects.
class CDAPTractorObjects : public CDAPacket
{
public:
	CDAPTractorObjects();
	DECLARE_PACKET_STREAM();

	unsigned int ship = 0;
	unsigned short unknown24 = 0;
	std::vector<unsigned int> objects;
};

/*
 * A dialog the server pops up (title, text and the buttons it offers), or
 * the button the player pressed (the texts left empty). Wire: the title and
 * the text (flattened FmtStr, see CDAPSetMissionLog), button.
 */
class CDAPPopUpDialog : public CDAPacket
{
public:
	CDAPPopUpDialog();
	DECLARE_PACKET_STREAM();

	FmtStr title;
	FmtStr text;
	unsigned int button = 0;
};

/*
 * The player's weapon groups as the server keeps them ("wg = <number>,
 * <hardpoint>" lines). Wire: the length of the text (32 bits) and its
 * characters (sent without a terminator).
 */
class CDAPSetWeaponGroup : public CDAPacket
{
public:
	CDAPSetWeaponGroup();
	DECLARE_PACKET_STREAM();

	std::string groups;
};

/*
 * The client's new visit and the server's visits of the character. Wire: the
 * size of the rest (32 bits), the count (32 bits), and per visit its id (32
 * bits) and flags (8 bits).
 */
class CDAPSetVisitedState : public CDAPacket
{
public:
	CDAPSetVisitedState();
	DECLARE_PACKET_STREAM();

	std::vector<VisitEntry> visits;
};

/*
 * The client's request (the two ends of the path) and the server's answer
 * (the path), one shape both ways. Wire: the size of the rest (32 bits), the
 * id (32 bits), the count (32 bits), failed (8 bits) and three bytes of
 * padding (sent as 0), and per waypoint its x, y, z, object and system (32
 * bits each).
 */
class CDAPRequestBestPath : public CDAPacket
{
public:
	CDAPRequestBestPath();
	DECLARE_PACKET_STREAM();

	BestPath path;
};

/*
 * The client's request and the server's answer, two shapes. Wire: the size of
 * the rest (32 bits), then for the request a 0 (32 bits); for the answer the
 * missions completed, aborted and failed, the cash earned and the time played
 * (floats), the systems, bases and holes visited, the count of kills, the
 * rank, the worth, the money to the next rank and the count of feelings (32
 * bits each), then per kill its type and count and per feeling its group and
 * feeling (32 bits each).
 */
class CDAPRequestPlayerStats : public CDAPacket
{
public:
	CDAPRequestPlayerStats();
	DECLARE_PACKET_STREAM();

	bool answer = false;					// the server's answer (stats), not the client's request
	PlayerStats stats;
};

/*
 * The client's request (no positions) and the server's answer. Wire: the size
 * of the rest (32 bits), the count (32 bits), and per position its x, y, z,
 * base, system and reputation (32 bits each).
 */
class CDAPRequestGroupPositions : public CDAPacket
{
public:
	CDAPRequestGroupPositions();
	DECLARE_PACKET_STREAM();

	std::vector<GroupPosition> positions;
};

/*
 * The mission log, either way. Wire: the size of the rest (32 bits), the type
 * and the count of entries (32 bits each), then the entries, each a flattened
 * FmtStr (its id, 32 bits, the count of values, 16 bits, and per value its
 * type, 16 bits, its index, 8 bits, and its value: a nested FmtStr flattened
 * in place, a NavMarker's 20 bytes, else 32 bits).
 */
class CDAPSetMissionLog : public CDAPacket
{
public:
	CDAPSetMissionLog();
	DECLARE_PACKET_STREAM();

	MissionLogData log;
};

/*
 * The HUD's interface state (InterfaceStateBits), either way. Wire: the size of
 * the rest (32 bits, 4) and the state (32 bits).
 */
class CDAPSetInterfaceState : public CDAPacket
{
public:
	CDAPSetInterfaceState();
	DECLARE_PACKET_STREAM();

	int state = 0;
};

/*
 * The client's request and the server's answer, one shape. Wire: the size of
 * the rest (32 bits, 4) and the level (32 bits): 0 in the request (not looked
 * at), the player's rank in the answer (-1 in multiplayer).
 */
class CDAPRequestRankLevel : public CDAPacket
{
public:
	CDAPRequestRankLevel();
	DECLARE_PACKET_STREAM();

	int level = 0;
};

#endif // FLPACKETCOMMON_H
