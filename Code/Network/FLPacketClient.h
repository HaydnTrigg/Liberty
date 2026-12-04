#pragma once

#ifndef FLPACKETCLIENT_H
#define FLPACKETCLIENT_H

#include <Common/CHARACTER_ID.h>

#include "EquipListPacket.h"
#include "FLPacketCommon.h"

/*
 * FLPacketClient.h
 *
 * The packets the client sends (FLPACKET_CLIENT_*); see FLPacketCommon.h for
 * the conventions.
 */

constexpr unsigned int FLPACKET_CLIENT_LOGIN = MakePacketType(PACKET_CLIENT, 0x01);
constexpr unsigned int FLPACKET_CLIENT_MUNCOLLISION = MakePacketType(PACKET_CLIENT, 0x03);
constexpr unsigned int FLPACKET_CLIENT_REQUESTLAUNCH = MakePacketType(PACKET_CLIENT, 0x04);
constexpr unsigned int FLPACKET_CLIENT_REQUESTCHARINFO = MakePacketType(PACKET_CLIENT, 0x05);
constexpr unsigned int FLPACKET_CLIENT_SELECTCHARACTER = MakePacketType(PACKET_CLIENT, 0x06);
constexpr unsigned int FLPACKET_CLIENT_ENTERBASE = MakePacketType(PACKET_CLIENT, 0x07);
constexpr unsigned int FLPACKET_CLIENT_REQUESTBASEINFO = MakePacketType(PACKET_CLIENT, 0x08);
constexpr unsigned int FLPACKET_CLIENT_REQUESTLOCATIONINFO = MakePacketType(PACKET_CLIENT, 0x09);
constexpr unsigned int FLPACKET_CLIENT_GFREQUESTSHIPINFO = MakePacketType(PACKET_CLIENT, 0x0A);
constexpr unsigned int FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE = MakePacketType(PACKET_CLIENT, 0x0B);
constexpr unsigned int FLPACKET_CLIENT_OBJCOLLISION = MakePacketType(PACKET_CLIENT, 0x0C);
constexpr unsigned int FLPACKET_CLIENT_EXITBASE = MakePacketType(PACKET_CLIENT, 0x0D);
constexpr unsigned int FLPACKET_CLIENT_ENTERLOCATION = MakePacketType(PACKET_CLIENT, 0x0E);
constexpr unsigned int FLPACKET_CLIENT_EXITLOCATION = MakePacketType(PACKET_CLIENT, 0x0F);
constexpr unsigned int FLPACKET_CLIENT_REQUESTCREATESHIP = MakePacketType(PACKET_CLIENT, 0x10);
constexpr unsigned int FLPACKET_CLIENT_GFGOODSELL = MakePacketType(PACKET_CLIENT, 0x11);
constexpr unsigned int FLPACKET_CLIENT_GFGOODBUY = MakePacketType(PACKET_CLIENT, 0x12);
constexpr unsigned int FLPACKET_CLIENT_GFSELECTOBJECT = MakePacketType(PACKET_CLIENT, 0x13);
constexpr unsigned int FLPACKET_CLIENT_MISSIONRESPONSE = MakePacketType(PACKET_CLIENT, 0x14);
constexpr unsigned int FLPACKET_CLIENT_REQSHIPARCH = MakePacketType(PACKET_CLIENT, 0x15);
constexpr unsigned int FLPACKET_CLIENT_REQEQUIPMENT = MakePacketType(PACKET_CLIENT, 0x16);
constexpr unsigned int FLPACKET_CLIENT_REQCARGO = MakePacketType(PACKET_CLIENT, 0x17);
constexpr unsigned int FLPACKET_CLIENT_REQADDITEM = MakePacketType(PACKET_CLIENT, 0x18);
constexpr unsigned int FLPACKET_CLIENT_REQREMOVEITEM = MakePacketType(PACKET_CLIENT, 0x19);
constexpr unsigned int FLPACKET_CLIENT_REQMODIFYITEM = MakePacketType(PACKET_CLIENT, 0x1A);
constexpr unsigned int FLPACKET_CLIENT_REQSETCASH = MakePacketType(PACKET_CLIENT, 0x1B);
constexpr unsigned int FLPACKET_CLIENT_REQCHANGECASH = MakePacketType(PACKET_CLIENT, 0x1C);
constexpr unsigned int FLPACKET_CLIENT_SAVEGAME = MakePacketType(PACKET_CLIENT, 0x1E);
constexpr unsigned int FLPACKET_CLIENT_MINEASTEROID = MakePacketType(PACKET_CLIENT, 0x20);
constexpr unsigned int FLPACKET_CLIENT_DBGCREATESHIP = MakePacketType(PACKET_CLIENT, 0x22);
constexpr unsigned int FLPACKET_CLIENT_DBGLOADSYSTEM = MakePacketType(PACKET_CLIENT, 0x23);
constexpr unsigned int FLPACKET_CLIENT_DOCK = MakePacketType(PACKET_CLIENT, 0x24);
constexpr unsigned int FLPACKET_CLIENT_DBGDESTROYOBJECT = MakePacketType(PACKET_CLIENT, 0x25);
constexpr unsigned int FLPACKET_CLIENT_CARGOSCAN = MakePacketType(PACKET_CLIENT, 0x2B);
constexpr unsigned int FLPACKET_CLIENT_DBGCONSOLE = MakePacketType(PACKET_CLIENT, 0x2D);
constexpr unsigned int FLPACKET_CLIENT_DBGFREESYSTEM = MakePacketType(PACKET_CLIENT, 0x2E);
constexpr unsigned int FLPACKET_CLIENT_SETMANEUVER = MakePacketType(PACKET_CLIENT, 0x2F);
constexpr unsigned int FLPACKET_CLIENT_DBGRELOCATE_SHIP = MakePacketType(PACKET_CLIENT, 0x30);
constexpr unsigned int FLPACKET_CLIENT_REQUEST_EVENT = MakePacketType(PACKET_CLIENT, 0x31);
constexpr unsigned int FLPACKET_CLIENT_REQUEST_CANCEL = MakePacketType(PACKET_CLIENT, 0x32);
constexpr unsigned int FLPACKET_CLIENT_INTERFACEITEMUSED = MakePacketType(PACKET_CLIENT, 0x35);
constexpr unsigned int FLPACKET_CLIENT_REQCOLLISIONGROUPS = MakePacketType(PACKET_CLIENT, 0x36);
constexpr unsigned int FLPACKET_CLIENT_COMMCOMPLETE = MakePacketType(PACKET_CLIENT, 0x37);
constexpr unsigned int FLPACKET_CLIENT_REQUESTNEWCHARINFO = MakePacketType(PACKET_CLIENT, 0x38);
constexpr unsigned int FLPACKET_CLIENT_CREATENEWCHAR = MakePacketType(PACKET_CLIENT, 0x39);
constexpr unsigned int FLPACKET_CLIENT_DESTROYCHAR = MakePacketType(PACKET_CLIENT, 0x3A);
constexpr unsigned int FLPACKET_CLIENT_REQHULLSTATUS = MakePacketType(PACKET_CLIENT, 0x3B);
constexpr unsigned int FLPACKET_CLIENT_GFGOODVAPORIZED = MakePacketType(PACKET_CLIENT, 0x3C);
constexpr unsigned int FLPACKET_CLIENT_BADLANDSOBJCOLLISION = MakePacketType(PACKET_CLIENT, 0x3D);
constexpr unsigned int FLPACKET_CLIENT_LAUNCHCOMPLETE = MakePacketType(PACKET_CLIENT, 0x3E);
constexpr unsigned int FLPACKET_CLIENT_HAIL = MakePacketType(PACKET_CLIENT, 0x3F);
constexpr unsigned int FLPACKET_CLIENT_REQUEST_USE_ITEM = MakePacketType(PACKET_CLIENT, 0x40);
constexpr unsigned int FLPACKET_CLIENT_ABORT_MISSION = MakePacketType(PACKET_CLIENT, 0x41);
constexpr unsigned int FLPACKET_CLIENT_SKIP_AUTOSAVE = MakePacketType(PACKET_CLIENT, 0x42);
constexpr unsigned int FLPACKET_CLIENT_JUMPINCOMPLETE = MakePacketType(PACKET_CLIENT, 0x43);
constexpr unsigned int FLPACKET_CLIENT_REQINVINCIBILITY = MakePacketType(PACKET_CLIENT, 0x44);
constexpr unsigned int FLPACKET_CLIENT_MISSIONSAVEB = MakePacketType(PACKET_CLIENT, 0x45);
constexpr unsigned int FLPACKET_CLIENT_REQDIFFICULTYSCALE = MakePacketType(PACKET_CLIENT, 0x46);
constexpr unsigned int FLPACKET_CLIENT_RTCDONE = MakePacketType(PACKET_CLIENT, 0x47);

//--------------------------------------------------------------------------//
// Login and characters
//--------------------------------------------------------------------------//

/*
 * SLoginData. Wire: unknown400, the lengths of the two strings (bytes, in
 * characters), the account (made lower case) and unknown200 as UTF-16
 * characters. The reader takes a length beyond its member as 0.
 */
class CDAPLogin : public CDAPacket
{
public:
	CDAPLogin();
	DECLARE_PACKET_STREAM();

	SLoginData data = {};
};

class CDAPRequestCharInfo : public CDAPacket
{
public:
	CDAPRequestCharInfo();
};

/*
 * A character: its file name as a 16 bit length and the characters. The
 * reader refuses a name that is too long for the member (PACKET_E_TOO_LONG).
 */
class CDAPCharacterIdPacket : public CDAPacket
{
public:
	DECLARE_PACKET_STREAM();

	CHARACTER_ID id;
};

class CDAPSelectCharacter : public CDAPCharacterIdPacket
{
public:
	CDAPSelectCharacter();
};

class CDAPDestroyChar : public CDAPCharacterIdPacket
{
public:
	CDAPDestroyChar();
};

class CDAPRequestNewCharInfo : public CDAPacket
{
public:
	CDAPRequestNewCharInfo();
};

/*
 * SCreateCharacterInfo. Wire: the name as a 16 bit length and the UTF-16
 * characters, then nickName, base, package, pilot. The reader keeps the
 * first 23 characters of the name.
 */
class CDAPCreateNewChar : public CDAPacket
{
public:
	CDAPCreateNewChar();
	DECLARE_PACKET_STREAM();

	SCreateCharacterInfo data = {};
};

// Wire: the description as a 32 bit length and the UTF-16 characters. The
// character id is not transmitted.
class CDAPSaveGame : public CDAPacket
{
public:
	CDAPSaveGame();
	~CDAPSaveGame();
	DECLARE_PACKET_STREAM();

	// Takes a copy of 'length' characters (with the terminator).
	void SetDescription(const unsigned short* string, unsigned int length);

	CHARACTER_ID id;
	unsigned short* description = nullptr;	// new[]
	unsigned int descriptionLength = 0;		// in characters
};

class CDAPSkipAutosave : public CDAPacket
{
public:
	CDAPSkipAutosave();
};

class CDAPMissionSaveB : public CDAPValuePacket
{
public:
	CDAPMissionSaveB();
};

//--------------------------------------------------------------------------//
// Bases and locations
//--------------------------------------------------------------------------//

class CDAPEnterBase : public CDAPValuePacket
{
public:
	CDAPEnterBase();
};

class CDAPExitBase : public CDAPValuePacket
{
public:
	CDAPExitBase();
};

class CDAPEnterLocation : public CDAPValuePacket
{
public:
	CDAPEnterLocation();
};

class CDAPExitLocation : public CDAPValuePacket
{
public:
	CDAPExitLocation();
};

// A 32 bit value and a flag.
class CDAPInfoRequestPacket : public CDAPacket
{
public:
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	bool unknown24 = false;
};

class CDAPRequestBaseInfo : public CDAPInfoRequestPacket
{
public:
	CDAPRequestBaseInfo();
};

class CDAPRequestLocationInfo : public CDAPInfoRequestPacket
{
public:
	CDAPRequestLocationInfo();
};

class CDAPRequestLaunch : public CDAPValuePacket
{
public:
	CDAPRequestLaunch();
};

class CDAPLaunchComplete : public CDAPValuePairPacket
{
public:
	CDAPLaunchComplete();
};

class CDAPJumpInComplete : public CDAPValuePairPacket
{
public:
	CDAPJumpInComplete();
};

class CDAPSystemSwitchOutComplete : public CDAPValuePacket
{
public:
	CDAPSystemSwitchOutComplete();
};

class CDAPRequestCreateShip : public CDAPacket
{
public:
	CDAPRequestCreateShip();
};

class CDAPDock : public CDAPValuePacket
{
public:
	CDAPDock();
};

class CDAPGFRequestShipInfo : public CDAPacket
{
public:
	CDAPGFRequestShipInfo();
};

class CDAPGFSelectObject : public CDAPValuePacket
{
public:
	CDAPGFSelectObject();
};

// SGFGoodBuyInfo.
class CDAPGFGoodBuy : public CDAPacket
{
public:
	CDAPGFGoodBuy();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned int unknown2C = 0;
};

// SGFGoodSellInfo.
class CDAPGFGoodSell : public CDAPValueTripletPacket
{
public:
	CDAPGFGoodSell();
};

// SGFGoodVaporizedInfo.
class CDAPGFGoodVaporized : public CDAPValueTripletPacket
{
public:
	CDAPGFGoodVaporized();
};

//--------------------------------------------------------------------------//
// Equipment, cargo, money
//--------------------------------------------------------------------------//

class CDAPReqShipArch : public CDAPValuePacket
{
public:
	CDAPReqShipArch();
};

class CDAPReqEquipment : public CDAPEquipListPacket
{
public:
	CDAPReqEquipment();
};

class CDAPReqCargo : public CDAPEquipListPacket
{
public:
	CDAPReqCargo();
};

/*
 * Wire: goodID, count, status, mounted, the hardpoint as a 32 bit length
 * (with the terminator) and the characters.
 */
class CDAPReqAddItem : public CDAPacket
{
public:
	CDAPReqAddItem();
	~CDAPReqAddItem();
	DECLARE_PACKET_STREAM();

	// Takes a copy of 'length' characters (with the terminator).
	void SetHardpoint(const char* string, unsigned int length);

	unsigned int goodID = 0;
	int count = 0;
	unsigned int hardpointLength = 0;
	float status = 0.0f;
	bool mounted = false;
	char* hardpoint = nullptr;			// new[]
};

// Wire: slotID, count, status, mounted, the hardpoint as for CDAPReqAddItem.
class CDAPReqModifyItem : public CDAPacket
{
public:
	CDAPReqModifyItem();
	~CDAPReqModifyItem();
	DECLARE_PACKET_STREAM();

	// Takes a copy of 'length' characters (with the terminator).
	void SetHardpoint(const char* string, unsigned int length);

	int count = 0;
	unsigned int hardpointLength = 0;
	unsigned int slotID = 0;
	float status = 0.0f;
	bool mounted = false;
	char* hardpoint = nullptr;			// new[]
};

class CDAPReqRemoveItem : public CDAPValuePairPacket
{
public:
	CDAPReqRemoveItem();
};

class CDAPReqSetCash : public CDAPValuePacket
{
public:
	CDAPReqSetCash();
};

class CDAPReqChangeCash : public CDAPValuePacket
{
public:
	CDAPReqChangeCash();
};

class CDAPCargoScan : public CDAPValuePairPacket
{
public:
	CDAPCargoScan();
};

//--------------------------------------------------------------------------//
// Space
//--------------------------------------------------------------------------//

// SSPMunitionCollisionInfo.
class CDAPMunCollision : public CDAPacket
{
public:
	CDAPMunCollision();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned short unknown2C = 0;
	PacketVector pos;
};

// SSPObjCollisionInfo.
class CDAPObjCollision : public CDAPacket
{
public:
	CDAPObjCollision();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned short unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned short unknown2C = 0;
	float unknown30 = 0.0f;
};

// SSPBadLandsObjCollisionInfo.
class CDAPBadLandsObjCollision : public CDAPacket
{
public:
	CDAPBadLandsObjCollision();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned short unknown24 = 0;
	unsigned int unknown28 = 0;
};

// IServer::MineAsteroid.
class CDAPMineAsteroid : public CDAPacket
{
public:
	CDAPMineAsteroid();
	DECLARE_PACKET_STREAM();

	unsigned int systemID = 0;
	PacketVector pos;
	unsigned int crateID = 0;
	unsigned int lootID = 0;
	unsigned int count = 0;
};

// SSPUseItem.
class CDAPRequestUseItem : public CDAPacket
{
public:
	CDAPRequestUseItem();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned short unknown24 = 0;
	unsigned short unknown26 = 0;
};

class CDAPReqCollisionGroups : public CDAPCollisionGroupList
{
public:
	CDAPReqCollisionGroups();
};

class CDAPReqHullStatus : public CDAPFloatPacket
{
public:
	CDAPReqHullStatus();
};

class CDAPReqInvincibility : public CDAPacket
{
public:
	CDAPReqInvincibility();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned char unknown24 = 0;
	bool unknown25 = false;
};

class CDAPReqDifficultyScale : public CDAPFloatPacket
{
public:
	CDAPReqDifficultyScale();
};

// XSetManeuver.
class CDAPSetManeuver : public CDAPValueTripletPacket
{
public:
	CDAPSetManeuver();
};

//--------------------------------------------------------------------------//
// Missions, comms
//--------------------------------------------------------------------------//

class CDAPMissionResponse : public CDAPacket
{
public:
	CDAPMissionResponse();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	bool unknown28 = false;
};

class CDAPRequestEvent : public CDAPacket
{
public:
	CDAPRequestEvent();
	DECLARE_PACKET_STREAM();

	unsigned char unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned int unknown2C = 0;
	char unknown30 = 0;
};

class CDAPRequestCancel : public CDAPacket
{
public:
	CDAPRequestCancel();
	DECLARE_PACKET_STREAM();

	unsigned char unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	char unknown2C = 0;
};

class CDAPCommComplete : public CDAPacket
{
public:
	CDAPCommComplete();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned int unknown2C = 0;
};

class CDAPHail : public CDAPValueTripletPacket
{
public:
	CDAPHail();
};

class CDAPInterfaceItemUsed : public CDAPValuePacket
{
public:
	CDAPInterfaceItemUsed();
};

class CDAPAbortMission : public CDAPValuePacket
{
public:
	CDAPAbortMission();
};

class CDAPRTCDone : public CDAPValuePacket
{
public:
	CDAPRTCDone();
};

//--------------------------------------------------------------------------//
// Debugging
//--------------------------------------------------------------------------//

/*
 * Wire: 20 - 30, 34, 40, 4C, 5C; the three strings as 32 bit lengths (64 in
 * characters, 68 and 6C in bytes) and their characters; 70 - 7C, the count
 * 80 and its values (84).
 */
class CDAPDbgCreateShip : public CDAPacket
{
public:
	CDAPDbgCreateShip();
	~CDAPDbgCreateShip();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned int unknown24 = 0;
	unsigned int unknown28 = 0;
	unsigned int unknown2C = 0;
	unsigned int unknown30 = 0;
	PacketVector unknown34;
	PacketVector unknown40;
	PacketQuaternion unknown4C;
	unsigned int unknown5C = 0;
	unsigned short* unknown60 = nullptr;	// new[]
	unsigned int unknown64 = 0;
	unsigned int unknown68 = 0;
	unsigned int unknown6C = 0;
	unsigned int unknown70 = 0;
	unsigned int unknown74 = 0;
	unsigned int unknown78 = 0;
	unsigned int unknown7C = 0;
	unsigned int unknown80 = 0;
	unsigned int* unknown84 = nullptr;		// new[]
	char* unknown88 = nullptr;				// new[]
	char* unknown8C = nullptr;				// new[]
};

// Wire: the length of the string (32 bits) and its characters.
class CDAPDbgLoadSystem : public CDAPacket
{
public:
	CDAPDbgLoadSystem();
	~CDAPDbgLoadSystem();
	DECLARE_PACKET_STREAM();

	char* unknown20 = nullptr;				// new[]
	unsigned int unknown24 = 0;
};

class CDAPDbgFreeSystem : public CDAPacket
{
public:
	CDAPDbgFreeSystem();
};

class CDAPDbgDestroyObject : public CDAPacket
{
public:
	CDAPDbgDestroyObject();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	unsigned short unknown24 = 0;
};

class CDAPDbgRelocateShip : public CDAPacket
{
public:
	CDAPDbgRelocateShip();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	PacketVector unknown24;
};

class CDAPDbgConsole : public CDAPacket
{
public:
	CDAPDbgConsole();
	DECLARE_PACKET_STREAM();

	unsigned int unknown20 = 0;
	char text[128] = {};
};

#endif // FLPACKETCLIENT_H
