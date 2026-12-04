#pragma once

#ifndef FLPACKETSERVER_H
#define FLPACKETSERVER_H

#include <list>
#include <string>
#include <vector>

#include <Common/CHARACTER_ID.h>
#include <Common/AmbientScriptProperties.h>
#include <Common/CharacterProperties.h>
#include <Common/Costume.h>
#include <Common/CostumeHint.h>
#include <Common/DamageList.h>
#include <Common/MissionVendorAcceptance.h>
#include <Common/MissionVendorProperties.h>
#include <Common/NewsBroadcastProperties.h>
#include <Common/ScriptBehavior.h>

#include "CreateObjectPacket.h"
#include "EquipListPacket.h"
#include "FLPacketCommon.h"

/*
 * FLPacketServer.h
 *
 * The packets the server sends (FLPACKET_SERVER_*); see FLPacketCommon.h for
 * the conventions.
 */

constexpr unsigned int FLPACKET_SERVER_CONNECTRESPONSE = MakePacketType(PACKET_SERVER, 0x01);
constexpr unsigned int FLPACKET_SERVER_LOGINRESPONSE = MakePacketType(PACKET_SERVER, 0x02);
constexpr unsigned int FLPACKET_SERVER_CHARACTERINFO = MakePacketType(PACKET_SERVER, 0x03);
constexpr unsigned int FLPACKET_SERVER_CREATESHIP = MakePacketType(PACKET_SERVER, 0x04);
constexpr unsigned int FLPACKET_SERVER_DAMAGEOBJECT = MakePacketType(PACKET_SERVER, 0x05);
constexpr unsigned int FLPACKET_SERVER_DESTROYOBJECT = MakePacketType(PACKET_SERVER, 0x06);
constexpr unsigned int FLPACKET_SERVER_LAUNCH = MakePacketType(PACKET_SERVER, 0x07);
constexpr unsigned int FLPACKET_SERVER_CHARSELECTVERIFIED = MakePacketType(PACKET_SERVER, 0x08);
constexpr unsigned int FLPACKET_SERVER_ACTIVATEOBJECT = MakePacketType(PACKET_SERVER, 0x0A);
constexpr unsigned int FLPACKET_SERVER_LAND = MakePacketType(PACKET_SERVER, 0x0B);
constexpr unsigned int FLPACKET_SERVER_SETSTARTROOM = MakePacketType(PACKET_SERVER, 0x0D);
constexpr unsigned int FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST = MakePacketType(PACKET_SERVER, 0x0E);
constexpr unsigned int FLPACKET_SERVER_GFCOMPLETECHARLIST = MakePacketType(PACKET_SERVER, 0x0F);
constexpr unsigned int FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST = MakePacketType(PACKET_SERVER, 0x10);
constexpr unsigned int FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST = MakePacketType(PACKET_SERVER, 0x11);
constexpr unsigned int FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST = MakePacketType(PACKET_SERVER, 0x13);
constexpr unsigned int FLPACKET_SERVER_GFDESTROYNEWSBROADCAST = MakePacketType(PACKET_SERVER, 0x14);
constexpr unsigned int FLPACKET_SERVER_GFDESTROYCHARACTER = MakePacketType(PACKET_SERVER, 0x15);
constexpr unsigned int FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER = MakePacketType(PACKET_SERVER, 0x16);
constexpr unsigned int FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR = MakePacketType(PACKET_SERVER, 0x17);
constexpr unsigned int FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT = MakePacketType(PACKET_SERVER, 0x19);
constexpr unsigned int FLPACKET_SERVER_GFSCRIPTBEHAVIOR = MakePacketType(PACKET_SERVER, 0x1A);
constexpr unsigned int FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER = MakePacketType(PACKET_SERVER, 0x1D);
constexpr unsigned int FLPACKET_SERVER_GFUPDATENEWSBROADCAST = MakePacketType(PACKET_SERVER, 0x1E);
constexpr unsigned int FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT = MakePacketType(PACKET_SERVER, 0x1F);
constexpr unsigned int FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE = MakePacketType(PACKET_SERVER, 0x20);
constexpr unsigned int FLPACKET_SERVER_SYSTEM_SWITCH_OUT = MakePacketType(PACKET_SERVER, 0x21);
constexpr unsigned int FLPACKET_SERVER_SYSTEM_SWITCH_IN = MakePacketType(PACKET_SERVER, 0x22);
constexpr unsigned int FLPACKET_SERVER_SETSHIPARCH = MakePacketType(PACKET_SERVER, 0x23);
constexpr unsigned int FLPACKET_SERVER_SETEQUIPMENT = MakePacketType(PACKET_SERVER, 0x24);
constexpr unsigned int FLPACKET_SERVER_SETCARGO = MakePacketType(PACKET_SERVER, 0x25);
constexpr unsigned int FLPACKET_SERVER_GFUPDATECHAR = MakePacketType(PACKET_SERVER, 0x26);
constexpr unsigned int FLPACKET_SERVER_REQUESTCREATESHIPRESP = MakePacketType(PACKET_SERVER, 0x27);
constexpr unsigned int FLPACKET_SERVER_CREATELOOT = MakePacketType(PACKET_SERVER, 0x28);
constexpr unsigned int FLPACKET_SERVER_SETREPUTATION = MakePacketType(PACKET_SERVER, 0x29);
constexpr unsigned int FLPACKET_SERVER_ADJUSTATTITUDE = MakePacketType(PACKET_SERVER, 0x2A);
constexpr unsigned int FLPACKET_SERVER_SETGROUPFEELINGS = MakePacketType(PACKET_SERVER, 0x2B);
constexpr unsigned int FLPACKET_SERVER_CREATEMINE = MakePacketType(PACKET_SERVER, 0x2C);
constexpr unsigned int FLPACKET_SERVER_CREATECOUNTER = MakePacketType(PACKET_SERVER, 0x2D);
constexpr unsigned int FLPACKET_SERVER_SETADDITEM = MakePacketType(PACKET_SERVER, 0x2E);
constexpr unsigned int FLPACKET_SERVER_SETREMOVEITEM = MakePacketType(PACKET_SERVER, 0x2F);
constexpr unsigned int FLPACKET_SERVER_SETCASH = MakePacketType(PACKET_SERVER, 0x30);
constexpr unsigned int FLPACKET_SERVER_EXPLODEASTEROIDMINE = MakePacketType(PACKET_SERVER, 0x31);
constexpr unsigned int FLPACKET_SERVER_REQUESTSPACESCRIPT = MakePacketType(PACKET_SERVER, 0x32);
constexpr unsigned int FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE = MakePacketType(PACKET_SERVER, 0x33);
constexpr unsigned int FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE = MakePacketType(PACKET_SERVER, 0x34);
constexpr unsigned int FLPACKET_SERVER_SETMISSIONOBJECTIVES = MakePacketType(PACKET_SERVER, 0x35);
constexpr unsigned int FLPACKET_SERVER_CREATEGUIDED = MakePacketType(PACKET_SERVER, 0x37);
constexpr unsigned int FLPACKET_SERVER_ITEMTRACTORED = MakePacketType(PACKET_SERVER, 0x38);
constexpr unsigned int FLPACKET_SERVER_SCANNOTIFY = MakePacketType(PACKET_SERVER, 0x39);
constexpr unsigned int FLPACKET_SERVER_REPAIROBJECT = MakePacketType(PACKET_SERVER, 0x3C);
constexpr unsigned int FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE = MakePacketType(PACKET_SERVER, 0x3D);
constexpr unsigned int FLPACKET_SERVER_SETNUMKILLS = MakePacketType(PACKET_SERVER, 0x3E);
constexpr unsigned int FLPACKET_SERVER_SETMISSIONSUCCESSES = MakePacketType(PACKET_SERVER, 0x3F);
constexpr unsigned int FLPACKET_SERVER_SETMISSIONFAILURES = MakePacketType(PACKET_SERVER, 0x40);
constexpr unsigned int FLPACKET_SERVER_BURNFUSE = MakePacketType(PACKET_SERVER, 0x41);
constexpr unsigned int FLPACKET_SERVER_CREATESOLAR = MakePacketType(PACKET_SERVER, 0x42);
constexpr unsigned int FLPACKET_SERVER_SET_STORY_CUE = MakePacketType(PACKET_SERVER, 0x43);
constexpr unsigned int FLPACKET_SERVER_REQUEST_RETURNED = MakePacketType(PACKET_SERVER, 0x44);
constexpr unsigned int FLPACKET_SERVER_SET_MISSION_MESSAGE = MakePacketType(PACKET_SERVER, 0x45);
constexpr unsigned int FLPACKET_SERVER_MARKOBJ = MakePacketType(PACKET_SERVER, 0x46);
constexpr unsigned int FLPACKET_SERVER_CFGINTERFACENOTIFICATION = MakePacketType(PACKET_SERVER, 0x47);
constexpr unsigned int FLPACKET_SERVER_SETCOLLISIONGROUPS = MakePacketType(PACKET_SERVER, 0x48);
constexpr unsigned int FLPACKET_SERVER_SETHULLSTATUS = MakePacketType(PACKET_SERVER, 0x49);
constexpr unsigned int FLPACKET_SERVER_SETGUIDEDTARGET = MakePacketType(PACKET_SERVER, 0x4A);
constexpr unsigned int FLPACKET_SERVER_SET_CAMERA = MakePacketType(PACKET_SERVER, 0x4B);
constexpr unsigned int FLPACKET_SERVER_REVERT_CAMERA = MakePacketType(PACKET_SERVER, 0x4C);
constexpr unsigned int FLPACKET_SERVER_LOADHINT = MakePacketType(PACKET_SERVER, 0x4D);
constexpr unsigned int FLPACKET_SERVER_SETDIRECTIVE = MakePacketType(PACKET_SERVER, 0x4E);
constexpr unsigned int FLPACKET_SERVER_SENDCOMM = MakePacketType(PACKET_SERVER, 0x4F);
constexpr unsigned int FLPACKET_SERVER_USE_ITEM = MakePacketType(PACKET_SERVER, 0x51);
constexpr unsigned int FLPACKET_SERVER_PLAYERLIST = MakePacketType(PACKET_SERVER, 0x52);
constexpr unsigned int FLPACKET_SERVER_FORMATION_UPDATE = MakePacketType(PACKET_SERVER, 0x53);
constexpr unsigned int FLPACKET_SERVER_MISCOBJUPDATE = MakePacketType(PACKET_SERVER, 0x54);
constexpr unsigned int FLPACKET_SERVER_OBJECTCARGOUPDATE = MakePacketType(PACKET_SERVER, 0x55);
constexpr unsigned int FLPACKET_SERVER_SENDNNMESSAGE = MakePacketType(PACKET_SERVER, 0x56);
constexpr unsigned int FLPACKET_SERVER_SET_MUSIC = MakePacketType(PACKET_SERVER, 0x57);
constexpr unsigned int FLPACKET_SERVER_CANCEL_MUSIC = MakePacketType(PACKET_SERVER, 0x58);
constexpr unsigned int FLPACKET_SERVER_PLAY_SOUND_EFFECT = MakePacketType(PACKET_SERVER, 0x59);
constexpr unsigned int FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY = MakePacketType(PACKET_SERVER, 0x5A);
constexpr unsigned int FLPACKET_SERVER_MISSIONSAVEA = MakePacketType(PACKET_SERVER, 0x5B);

//--------------------------------------------------------------------------//
// Login and characters
//--------------------------------------------------------------------------//

class CDAPConnectResponse : public CDAPValuePacket
{
public:
	CDAPConnectResponse();
};

class CDAPLoginResponse : public CDAPacket
{
public:
	CDAPLoginResponse();
	DECLARE_PACKET_STREAM();

	unsigned char unknown20 = 0;
};

/*
 * The characters of an account. Wire: the count (8 bits); per character the
 * file name (16 bit length, the characters), unknown200, unknown201, in use, name and
 * description (16 bit length, the UTF-16 characters), the values 224 - 25C
 * (228 and 22C swapped), each costume as a flag byte and, when there is one,
 * its five values and the accessories, the equipment as a count byte and its
 * items, the collision groups as a 32 bit count and their id / health; then
 * unknown20.
 */
class CDAPCharacterInfo : public CDAPacket
{
public:
	// One character, the way the packet keeps it.
	struct Character
	{
		Character() = default;
		~Character();

		Character(const Character&) = delete;
		Character& operator=(const Character&) = delete;

		CHARACTER_ID id;
		unsigned char unknown200 = 0;
		unsigned char unknown201 = 0;
		unsigned char inUse = 0;
		std::wstring name;
		std::wstring description;
		unsigned int unknown224 = 0;
		unsigned int unknown228 = 0;
		unsigned int unknown22C = 0;
		unsigned int unknown230 = 0;
		unsigned int unknown234 = 0;
		unsigned int unknown238 = 0;
		unsigned int unknown23C = 0;
		unsigned int unknown240 = 0;
		unsigned int unknown244 = 0;
		unsigned int unknown248 = 0;
		unsigned int unknown24C = 0;
		float unknown250 = 0.0f;
		unsigned int unknown254 = 0;
		unsigned int unknown258 = 0;
		unsigned int unknown25C = 0;
		unsigned char unknown260 = 0;			// the number of items of equipment
		PacketEquipList equipment;
		CollisionGroupList collisionGroups;
		PacketCostume* costume = nullptr;		// new
		PacketCostume* commCostume = nullptr;	// new
	};

	CDAPCharacterInfo();
	~CDAPCharacterInfo();
	DECLARE_PACKET_STREAM();

	// Appends copies of the characters to 'list'; the caller owns them.
	void GetCharacters(std::list<Character*>& list) const;

	// Takes copies of the characters of 'list'.
	void SetCharacters(const std::list<Character*>& list);

	unsigned int unknown20 = 0;
	std::list<Character*> characters;
};

class CDAPCharSelectVerified : public CDAPacket
{
public:
	CDAPCharSelectVerified();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	double unknown28 = 0.0;
	bool accepted = false;
};

/*
 * A character of a room of a base. Wire: the size of the rest (32 bits), then
 * packed: the id, client, room, individual name and affiliation (32 bits
 * each), the name, the costume's head, body, left and right hand and
 * accessory count (32 bits each) and its accessories (32 bits each, at most
 * 8), the script, the behavior (32 bits), the placement, and the occupancy,
 * posture and voice (32 bits each). A string is its length (32 bits) and
 * its characters (16 bits for the name, else 8) without a terminator.
 */
class CDAPGFUpdateChar : public CDAPacket
{
public:
	CDAPGFUpdateChar();
	DECLARE_PACKET_STREAM();

	CharacterProperties character;
};

class CDAPGFCompleteCharList : public CDAPValuePacket
{
public:
	CDAPGFCompleteCharList();
};

class CDAPGFDestroyCharacter : public CDAPValuePairPacket
{
public:
	CDAPGFDestroyCharacter();
};

class CDAPSetStartRoom : public CDAPValuePairPacket
{
public:
	CDAPSetStartRoom();
};

//--------------------------------------------------------------------------//
// Objects in space
//--------------------------------------------------------------------------//

/*
 * A ship (the values of CShipCreateInfo). Wire: the common values
 * (CreateObjectPacket.h), a flag byte (CREATESHIP_*), unknownA0, unknownB8 as
 * a signed byte, unknownC0, unknownC2; for a player's ship unknownBC as a
 * byte, unknownC4 and (multiplayer) the name as a length byte and the UTF-16
 * characters, for any other ship (multiplayer) the two parts of the name
 * (flattened FmtStr, see CDAPSetMissionLog); then (multiplayer) affiliation
 * and the attitude as a signed byte.
 */
class CDAPCreateShip : public CDAPCreateObjectPacket
{
public:
	CDAPCreateShip();
	~CDAPCreateShip();
	DECLARE_PACKET_STREAM();

	// Takes a copy of the string.
	void SetName(const unsigned short* string);

	bool unknown9C = false;
	PacketVector unknownA0;
	PacketVector unknownAC;				// (not transmitted)
	float unknownB8 = 0.0f;
	unsigned int unknownBC = 0;			// the owning player; the flag CREATESHIP_PLAYER
	unsigned short unknownC0 = 0;
	unsigned char unknownC2 = 0;
	unsigned short unknownC4 = 0;
	FmtStr firstName;
	FmtStr secondName;
	unsigned int nameLength = 0;		// in characters, without the terminator
	unsigned short* name = nullptr;		// new[]
	unsigned int affiliation = 0;
	float attitude = 0.0f;
	bool unknownE8 = false;
};

/*
 * A solar (the values of CSolarCreateInfo). Wire: the common values,
 * unknown9C, unknown9D; then (multiplayer) affiliation, the attitude as a
 * signed byte and the two parts of the name (flattened FmtStr, see
 * CDAPSetMissionLog).
 */
class CDAPCreateSolar : public CDAPCreateObjectPacket
{
public:
	CDAPCreateSolar();
	DECLARE_PACKET_STREAM();

	bool unknown9C = false;
	bool unknown9D = false;
	FmtStr firstName;
	FmtStr secondName;
	unsigned int affiliation = 0;
	float attitude = 0.0f;
};

// FLPACKET_CREATEGUIDED. Wire: the archetype as its 16 bit id, 28 - 38,
// 3C, the orientation as four signed bytes. unknown20 is not transmitted.
class CDAPCreateGuided : public CDAPacket
{
public:
	CDAPCreateGuided();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned short unknown2C = 0;
	unsigned int unknown30 = 0;
	unsigned short unknown34 = 0;
	unsigned int unknown38 = 0;
	PacketVector unknown3C;
	PacketQuaternion unknown48;
};

/*
 * FLPACKET_CREATEMINE. Wire: unknown20, the archetype as its 16 bit id, 28,
 * 2C, the position (40) and, in single player, 30, 4C and 58. unknown64 is
 * not transmitted.
 */
class CDAPCreateMine : public CDAPacket
{
public:
	CDAPCreateMine();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned short unknown2C = 0;
	PacketQuaternion unknown30;
	PacketVector unknown40;
	PacketVector unknown4C;
	PacketVector unknown58;
	unsigned int unknown64 = 0;
};

// FLPACKET_CREATECOUNTER.
class CDAPCreateCounter : public CDAPacket
{
public:
	CDAPCreateCounter();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned int unknown2C = 0;
	unsigned short unknown30 = 0;
	PacketQuaternion unknown34;
	PacketVector unknown44;
	PacketVector unknown50;
	PacketVector unknown5C;
};

/*
 * FLPACKET_CREATELOOT. Wire: unknown20, unknown24, the count (8 bits); per
 * item 00, 04 as its 16 bit id, 08, 0C, 10 as its 16 bit id, 14, 18, 1C,
 * (single player) 28 and 34, 44 and 45 as bytes.
 */
class CDAPCreateLoot : public CDAPacket
{
public:
	struct Item
	{
		unsigned int unknown00 = 0;
		unsigned int unknown04 = 0;
		float unknown08 = 0.0f;
		unsigned short unknown0C = 0;
		unsigned int unknown10 = 0;
		float unknown14 = 0.0f;
		unsigned int unknown18 = 0;
		PacketVector unknown1C;
		PacketVector unknown28;
		PacketQuaternion unknown34;
		bool unknown44 = false;
		bool unknown45 = false;
	};

	CDAPCreateLoot();
	DECLARE_PACKET_STREAM();

	void AddItem(const Item& item)
	{
		items.push_back(item);
	}

	std::list<Item>& GetItems()
	{
		return items;
	}

	unsigned int unknown20 = 0;
	unsigned char unknown24 = 0;
	std::list<Item> items;
};

// Wire: unknown20, unknown24, the position.
class CDAPExplodeAsteroidMine : public CDAPacket
{
public:
	CDAPExplodeAsteroidMine();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	PacketVector unknown24;
};

/*
 * FLPACKET_SERVER_DAMAGEOBJECT. Wire: unknown20, destroyed, cause,
 * inflictorID, the count (16 bits); per entry its sub-object, its fate as a
 * byte, its health.
 */
class CDAPDamageSpaceObj : public CDAPacket
{
public:
	CDAPDamageSpaceObj();
	DECLARE_PACKET_STREAM();

	int GetDamage(DamageList& list)
	{
		list = damage;
		return PACKET_OK;
	}

	void SetDamage(const DamageList& list)
	{
		damage = list;
	}

	unsigned int unknown20 = 0;
	DamageList damage;
};

class CDAPDestroyObject : public CDAPacket
{
public:
	CDAPDestroyObject();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned char unknown24 = 0;
};

class CDAPActivateObject : public CDAPacket
{
public:
	CDAPActivateObject();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned char unknown24 = 0;
	unsigned int unknown28 = 0;
};

class CDAPItemTractored : public CDAPacket
{
public:
	CDAPItemTractored();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned short unknown28 = 0;
	unsigned short unknown2A = 0;
};

class CDAPRepairObject : public CDAPValueTripletPacket
{
public:
	CDAPRepairObject();
};

class CDAPSetHullStatus : public CDAPFloatPacket
{
public:
	CDAPSetHullStatus();
};

class CDAPSetCollisionGroups : public CDAPCollisionGroupList
{
public:
	CDAPSetCollisionGroups();
};

class CDAPSetGuidedTarget : public CDAPacket
{
public:
	CDAPSetGuidedTarget();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned short unknown28 = 0;
};

class CDAPBurnFuse : public CDAPacket
{
public:
	CDAPBurnFuse();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned short unknown2C = 0;
	float unknown30 = 0.0f;
	float unknown34 = -1.0f;
	unsigned char unknown38 = 0;
};

class CDAPFormationUpdate : public CDAPacket
{
public:
	CDAPFormationUpdate();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	PacketVector unknown24;
};

// An AI directive (FLPACKET_SETDIRECTIVE), sent as the structure is in
// memory.
class CDAPSetDirective : public CDAPacket
{
public:
	CDAPSetDirective();
	DECLARE_PACKET_STREAM();

	FLPACKET_SETDIRECTIVE directive;
};

class CDAPUseItem : public CDAPacket
{
public:
	CDAPUseItem();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned short unknown24 = 0;
	unsigned short unknown26 = 0;
};

class CDAPMarkObj : public CDAPacket
{
public:
	CDAPMarkObj();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned char unknown24 = 0;
};

// The bits of CDAPMiscObjUpdate::flags: which values are sent.
enum
{
	MISCOBJ_UNKNOWN34 = 0x0001,
	MISCOBJ_UNKNOWN38 = 0x0002,		// with unknown3C
	MISCOBJ_UNKNOWN24 = 0x0004,
	MISCOBJ_UNKNOWN28 = 0x0008,
	MISCOBJ_UNKNOWN40 = 0x0010,
	MISCOBJ_UNKNOWN54 = 0x0020,
	MISCOBJ_UNKNOWN2C = 0x0040,
	MISCOBJ_UNKNOWN30 = 0x0080,
	MISCOBJ_UNKNOWN58 = 0x0100,
};

/*
 * Which of the values were set (SetUnknownXX) decides what is sent. Wire:
 * flags (16 bits), then in this order, if set: 28 (0x08), 24 (0x04), 34
 * (0x01), 38 and 3C (0x02), 40 (0x10, as a 16 bit length and the UTF-16
 * characters), 54 (0x20), 2C (0x40), 30 (0x80), the list (0x100, as a count
 * byte and the values).
 */
class CDAPMiscObjUpdate : public CDAPacket
{
public:
	CDAPMiscObjUpdate();
	DECLARE_PACKET_STREAM();

	void SetUnknown28(unsigned int value);
	void SetUnknown24(unsigned int value);
	void SetUnknown54(unsigned int value);
	void SetUnknown34(unsigned int value);
	void SetUnknown38(unsigned int value1, unsigned int value2);
	void SetUnknown40(const std::wstring& value);
	void SetUnknown30(unsigned int value);
	void SetUnknown2C(unsigned short value);
	void AddUnknown5C(unsigned int value);

	unsigned short flags = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned short unknown2C = 0;
	unsigned int unknown30 = 0;
	unsigned int unknown34 = 0;
	unsigned int unknown38 = 0;
	unsigned int unknown3C = 0;
	std::wstring unknown40;
	unsigned int unknown54 = 0xFFFFFFFF;
	std::vector<unsigned int> unknown58;
	unsigned char unknown68 = 0;		// the number of values in unknown58
};

class CDAPObjectCargoUpdate : public CDAPacket
{
public:
	CDAPObjectCargoUpdate();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned short unknown28 = 0;
	unsigned short unknown2A = 1;
	float unknown2C = 1.0f;
	unsigned char unknown30 = 0;
};

// Wire: unknown28, unknown24, the list.
class CDAPRemoteObjectCargoUpdate : public CDAPEquipListPacket
{
public:
	CDAPRemoteObjectCargoUpdate();
	DECLARE_PACKET_STREAM();

	unsigned char unknown24 = 0;
	unsigned int unknown28 = 0;
};

class CDAPScanNotify : public CDAPValuePairPacket
{
public:
	CDAPScanNotify();
};

//--------------------------------------------------------------------------//
// Launch, docking, systems
//--------------------------------------------------------------------------//

class CDAPLaunch : public CDAPacket
{
public:
	CDAPLaunch();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	PacketVector unknown2C;
	PacketQuaternion unknown38;
};

class CDAPLand : public CDAPValueTripletPacket
{
public:
	CDAPLand();
};

class CDAPSystemSwitchOut : public CDAPValuePairPacket
{
public:
	CDAPSystemSwitchOut();
};

class CDAPSystemSwitchIn : public CDAPacket
{
public:
	CDAPSystemSwitchIn();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	PacketVector unknown28;
	PacketQuaternion unknown34;
};

class CDAPRequestCreateShipResp : public CDAPacket
{
public:
	CDAPRequestCreateShipResp();
	DECLARE_PACKET_STREAM();

	bool unknown20 = false;
	unsigned int unknown24 = 0;
};

//--------------------------------------------------------------------------//
// Equipment, cargo, money
//--------------------------------------------------------------------------//

class CDAPSetShipArch : public CDAPValuePacket
{
public:
	CDAPSetShipArch();
};

class CDAPSetEquipment : public CDAPEquipListPacket
{
public:
	CDAPSetEquipment();
};

class CDAPSetCargo : public CDAPEquipListPacket
{
public:
	CDAPSetCargo();
};

/*
 * Wire: 20, 30, 24, 34, 38, 39, 2C, the hardpoint as a 32 bit length (with
 * the terminator) and the characters.
 */
class CDAPSetAddItem : public CDAPacket
{
public:
	CDAPSetAddItem();
	~CDAPSetAddItem();
	DECLARE_PACKET_STREAM();

	// Takes a copy of the string; length without the terminator.
	void SetHardpoint(const char* string, unsigned int length);

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int hardpointLength = 0;	// with the terminator
	unsigned int unknown2C = 0;
	unsigned int unknown30 = 0;
	float unknown34 = 0.0f;
	bool unknown38 = false;
	bool unknown39 = false;
	char* hardpoint = nullptr;			// new[]
};

class CDAPSetRemoveItem : public CDAPValueTripletPacket
{
public:
	CDAPSetRemoveItem();
};

class CDAPSetCash : public CDAPValuePacket
{
public:
	CDAPSetCash();
};

//--------------------------------------------------------------------------//
// Reputation
//--------------------------------------------------------------------------//

/*
 * FLPACKET_SETREPUTATION. Wire: a flag byte (SETREPUTATION_*), target, (flag)
 * affiliation; in single player (flags) the name as a length byte and the
 * UTF-16 characters, the two parts of the name (flattened FmtStr, see
 * CDAPSetMissionLog; sent when either has a string id) and the relations as
 * a count (8 or 16 bits) and their feeling / group. The multiplayer server
 * sends unknown30 instead of the relations.
 */
class CDAPSetReputation : public CDAPacket
{
public:
	CDAPSetReputation();
	~CDAPSetReputation();
	DECLARE_PACKET_STREAM();

	// Takes a copy of the string; length in characters, without the
	// terminator.
	void SetName(const unsigned short* string, unsigned int length);

	// Takes copies of the relations.
	void SetRelations(const std::list<FLPACKET_REPRELATION*>& list);

	// Appends copies of the relations to 'list'; the caller owns them.
	void GetRelations(std::list<FLPACKET_REPRELATION*>& list) const;

	FmtStr firstName;
	FmtStr secondName;
	float unknown30 = 0.0f;
	std::list<FLPACKET_REPRELATION*> relations;
	unsigned char flags = 0;
	unsigned int target = 0;			// the reputation instance
	unsigned int affiliation = 0xFFFFFFFF;
	unsigned int nameLength = 0;		// in characters, with the terminator
	unsigned short* name = nullptr;		// new[]
};

class CDAPAdjustAttitude : public CDAPacket
{
public:
	CDAPAdjustAttitude();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	float unknown24 = 0.0f;
};

/*
 * FLPACKET_SETGROUPFEELINGS. Wire: the name as a 32 bit length and the
 * characters, then the relations (feeling / group). As shipped, the writer
 * leaves out the 16 bit count of the relations that the reader expects.
 */
class CDAPSetGroupFeelings : public CDAPacket
{
public:
	CDAPSetGroupFeelings();
	~CDAPSetGroupFeelings();
	DECLARE_PACKET_STREAM();

	// Takes a copy of the first 'length' characters.
	void SetName(const char* string, unsigned int length);

	// Takes copies of the relations.
	void SetRelations(const std::list<FLPACKET_REPRELATION*>& list);

	// Appends copies of the relations to 'list'; the caller owns them.
	void GetRelations(std::list<FLPACKET_REPRELATION*>& list) const;

	char* name = nullptr;				// new[]
	unsigned int nameLength = 0;
	std::list<FLPACKET_REPRELATION*> relations;
};

//--------------------------------------------------------------------------//
// Missions, scripts, comms
//--------------------------------------------------------------------------//

/*
 * Wire: unknown20, the script as a 32 bit length (with the terminator) and
 * the characters. unknown28 and unknown34 are not transmitted.
 */
class CDAPRequestSpaceScript : public CDAPacket
{
public:
	CDAPRequestSpaceScript();
	~CDAPRequestSpaceScript();
	DECLARE_PACKET_STREAM();

	// Takes a copy of the string; length without the terminator.
	void SetScript(const char* string, unsigned int length);

	unsigned int unknown20 = 0;
	unsigned int scriptLength = 0;		// with the terminator
	Vector unknown28;
	bool unknown34 = true;
	char* script = nullptr;				// new[]
};

class CDAPSetMissionObjectiveState : public CDAPacket
{
public:
	CDAPSetMissionObjectiveState();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned short unknown28 = 0;
};

// Wire: 20, 24, the text (a flattened FmtStr, see CDAPSetMissionLog).
class CDAPReplaceMissionObjective : public CDAPacket
{
public:
	CDAPReplaceMissionObjective();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	FmtStr text;
};

/*
 * FLPACKET_SETMISSIONOBJECTIVES. Wire: 20, the number of objectives (38),
 * 24, 28, 30, per objective its byte and its text (each text a flattened
 * FmtStr, see CDAPSetMissionLog).
 */
class CDAPSetMissionObjectives : public CDAPacket
{
public:
	struct Objective
	{
		unsigned char unknown00 = 0;
		FmtStr text;
	};

	CDAPSetMissionObjectives();
	~CDAPSetMissionObjectives();
	DECLARE_PACKET_STREAM();

	// Appends the objective (new) and takes it over.
	void AddObjective(Objective* objective);

	// The objective at 'index'; null if there is none.
	Objective* GetObjective(unsigned int index);

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	FmtStr unknown28;
	FmtStr unknown30;
	unsigned int unknown38 = 0;			// the number of objectives
	std::list<Objective*> objectives;
};

// Wire: unknown28, the text (a flattened FmtStr, see CDAPSetMissionLog).
class CDAPSetMissionMessage : public CDAPacket
{
public:
	CDAPSetMissionMessage();
	DECLARE_PACKET_STREAM();

	FmtStr text;
	unsigned int unknown28 = 0;
};

class CDAPSetStoryCue : public CDAPValuePacket
{
public:
	CDAPSetStoryCue();
};

class CDAPRequestReturned : public CDAPacket
{
public:
	CDAPRequestReturned();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned char unknown24 = 0;
	char unknown25 = 0;
	char unknown26 = 0;
};

// Wire: unknown20, unknown28, unknown24.
class CDAPCfgInterfaceNotification : public CDAPacket
{
public:
	CDAPCfgInterfaceNotification();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned char unknown28 = 0;
};

class CDAPSetCamera : public CDAPacket
{
public:
	CDAPSetCamera();
	DECLARE_PACKET_STREAM();

	PacketVector unknown20;
	PacketQuaternion unknown2C;
	float unknown3C = 0.0f;
	float unknown40 = 0.0f;
};

class CDAPRevertCamera : public CDAPacket
{
public:
	CDAPRevertCamera();
};

/*
 * A costume the client will soon show (a comm head to load ahead). Wire: the
 * hint's kind (32 bits, 1), the costume's head, body, left and right hand,
 * the count of accessories (32 bits each) and the accessories.
 */
class CDAPLoadHint : public CDAPacket
{
public:
	CDAPLoadHint();
	DECLARE_PACKET_STREAM();

	CostumeHint hint;
};

/*
 * A comm (a voice line with the speaker's face). Wire: 20, 24, 28, unknown74
 * and, when it is set, the costume's head, body, the count of accessories
 * (8 bits) and the accessories; 60, the lines as a count byte and the ids,
 * unknown6C as 16 bits, unknown70 (0 .. 10) as a byte.
 */
class CDAPSendComm : public CDAPacket
{
public:
	CDAPSendComm();
	~CDAPSendComm();
	DECLARE_PACKET_STREAM();

	// Takes a copy of the ids.
	void SetLines(const unsigned int* ids, int count);

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	Costume costume;
	unsigned int unknown60 = 0;
	unsigned int* lines = nullptr;		// new[]
	char lineCount = 0;
	unsigned int unknown6C = 0;
	float unknown70 = 0.0f;
	bool unknown74 = true;				// the costume is sent
};

class CDAPSendNNMessage : public CDAPValuePacket
{
public:
	CDAPSendNNMessage();
};

class CDAPSetMusic : public CDAPacket
{
public:
	CDAPSetMusic();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned int unknown2C = 0;
	bool unknown30 = false;
	float unknown34 = 0.0f;
};

class CDAPCancelMusic : public CDAPacket
{
public:
	CDAPCancelMusic();
};

class CDAPPlaySoundEffect : public CDAPValuePacket
{
public:
	CDAPPlaySoundEffect();
};

class CDAPSetNumKills : public CDAPValuePacket
{
public:
	CDAPSetNumKills();
};

class CDAPSetMissionSuccesses : public CDAPValuePacket
{
public:
	CDAPSetMissionSuccesses();
};

class CDAPSetMissionFailures : public CDAPValuePacket
{
public:
	CDAPSetMissionFailures();
};

class CDAPMissionSaveA : public CDAPValuePacket
{
public:
	CDAPMissionSaveA();
};

/*
 * A player of the server. Wire: 20, 28, 2C, the name as a length byte (with
 * the terminator; 0 for none) and the UTF-16 characters.
 */
class CDAPPlayerList : public CDAPacket
{
public:
	CDAPPlayerList();
	~CDAPPlayerList();
	DECLARE_PACKET_STREAM();

	// Takes a copy of the name (none for null) and the value.
	void SetName(const unsigned short* string, unsigned int value);

	unsigned int unknown20 = 3;
	unsigned short* name = nullptr;		// new[], terminated
	unsigned int unknown28 = 0;
	unsigned char unknown2C = 0;
};

//--------------------------------------------------------------------------//
// Bases (GF)
//--------------------------------------------------------------------------//

/*
 * A script behavior of a room of a base. Wire: the size of the rest (32
 * bits), then packed: the id and room (32 bits each), placeEntities,
 * autoplay and skippable (8 bits each, 1 or 0), relocateLocation and
 * startRoom (32 bits each), bindCharacter (8 bits), the count of characters
 * (32 bits, at most 32) and per character its handle (32 bits) and fixture,
 * the count of strings (32 bits, at most 32) and per string the line and its
 * type (32 bits), the offerType, user and responseType (32 bits each), text1
 * and text2 (flattened FmtStr, see CDAPSetMissionLog) and the rtc (32 bits).
 * A string is its length (32 bits) and its characters without a terminator.
 */
class CDAPGFScriptBehavior : public CDAPacket
{
public:
	CDAPGFScriptBehavior();
	DECLARE_PACKET_STREAM();

	ScriptBehavior behavior;
};

/*
 * An offer of a base's mission vendor. Wire: the size of the rest (32 bits),
 * then packed: the id, base, offerID, responseType and type (32 bits each),
 * text0, text1 and text2 (flattened FmtStr, see CDAPSetMissionLog) and the
 * reward (32 bits).
 */
class CDAPGFUpdateMissionComputer : public CDAPacket
{
public:
	CDAPGFUpdateMissionComputer();
	DECLARE_PACKET_STREAM();

	MissionVendorProperties mission;
};

/*
 * A news item of a base. Wire: the size of the rest (32 bits), then packed:
 * the id and base (32 bits each), breaking and autoselect (8 bits each, 1 or
 * 0), the icon (32 bits), category, headline and text (flattened FmtStr, see
 * CDAPSetMissionLog), the logo (its length, 32 bits, and its characters
 * without a terminator) and the audio (32 bits).
 */
class CDAPGFUpdateNewsBroadcast : public CDAPacket
{
public:
	CDAPGFUpdateNewsBroadcast();
	DECLARE_PACKET_STREAM();

	NewsBroadcastProperties news;
};

/*
 * An ambient script of a room of a base. Wire: the size of the rest (32
 * bits), then packed: the id, room and type (32 bits each), loop (8 bits, 1
 * or 0) and the name (its length, 32 bits, and its characters without a
 * terminator).
 */
class CDAPGFUpdateAmbientScript : public CDAPacket
{
public:
	CDAPGFUpdateAmbientScript();
	DECLARE_PACKET_STREAM();

	AmbientScriptProperties script;
};

/*
 * The answer to a player who took a mission from a mission vendor. Wire: the
 * size of the rest (32 bits), then packed: the mission and base (32 bits
 * each), accepted (8 bits, 1 or 0) and the text (a flattened FmtStr, see
 * CDAPSetMissionLog).
 */
class CDAPGFMissionVendorAcceptance : public CDAPacket
{
public:
	CDAPGFMissionVendorAcceptance();
	DECLARE_PACKET_STREAM();

	MissionVendorAcceptance acceptance;
};

class CDAPGFMissionVendorWhyEmpty : public CDAPacket
{
public:
	CDAPGFMissionVendorWhyEmpty();
	DECLARE_PACKET_STREAM();

	unsigned char unknown20 = 0;
};

class CDAPGFCompleteMissionComputerList : public CDAPValuePacket
{
public:
	CDAPGFCompleteMissionComputerList();
};

class CDAPGFCompleteNewsBroadcastList : public CDAPValuePacket
{
public:
	CDAPGFCompleteNewsBroadcastList();
};

class CDAPGFCompleteScriptBehaviorList : public CDAPValuePacket
{
public:
	CDAPGFCompleteScriptBehaviorList();
};

class CDAPGFCompleteAmbientScriptList : public CDAPValuePacket
{
public:
	CDAPGFCompleteAmbientScriptList();
};

class CDAPGFDestroyMissionComputer : public CDAPValuePairPacket
{
public:
	CDAPGFDestroyMissionComputer();
};

class CDAPGFDestroyNewsBroadcast : public CDAPValuePairPacket
{
public:
	CDAPGFDestroyNewsBroadcast();
};

class CDAPGFDestroyScriptBehavior : public CDAPValuePairPacket
{
public:
	CDAPGFDestroyScriptBehavior();
};

class CDAPGFDestroyAmbientScript : public CDAPValuePairPacket
{
public:
	CDAPGFDestroyAmbientScript();
};

#endif // FLPACKETSERVER_H
