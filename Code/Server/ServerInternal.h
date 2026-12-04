#pragma once

#ifndef SERVERINTERNAL_H
#define SERVERINTERNAL_H

#include <string.h>

#include <windows.h>

#include <DACOM.h>
#include <FDump.h>

#include <Core/Utf16.h>

#include <Common/CBase.h>
#include <Common/CBeam.h>
#include <Common/CCounterMeasure.h>
#include <Common/CEqObj.h>
#include <Common/CGuided.h>
#include <Common/CLoot.h>
#include <Common/CMine.h>
#include <Common/CMunition.h>
#include <Common/CObject.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/CSolar.h>
#include <Common/Common.h>

#include "CPlayerGroup.h"
#include "FLNetTypes.h"
#include "IClient.h"
#include "IServer.h"
#include "PlayerDB.h"
#include "Server.h"
#include "pub.h"
#include "ControllerMessages.h"

/*
 * ServerInternal.h
 *
 * What the parts of the server share that is not exported: the globals of
 * the server object, the functions one part calls in another (each section
 * names the file that defines them), the server's reports and the casts of
 * the Common.dll objects.
 */

struct ISave;
struct GameObject;
struct Ship;
struct CShipCreateInfo;
struct CSolarCreateInfo;
struct FLPACKET_CREATELOOT_ITEM;
struct FLPACKET_CREATEMINE;
struct FLPACKET_CREATEGUIDED;
class StarSystem;
class INI_Reader;
class Quaternion;

namespace SubObjectID
{
	class EquipIdMaker;
}

namespace Archetype
{
	struct Ship;
}

namespace PhySys
{
	struct CreateParms;
}

//-----------------------------------------------------------------------------
// Reports
//-----------------------------------------------------------------------------

// The server's errors and warnings, as the game's code writes them: the
// source position, then the text (a printf format and its arguments).
#define SERVER_ERROR(format, ...) \
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: " format, __FILE__, __LINE__ __VA_OPT__(,) __VA_ARGS__)

#define SERVER_WARNING(format, ...) \
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: " format, __FILE__, __LINE__ __VA_OPT__(,) __VA_ARGS__)

// The multiplayer server's log of logins, accounts and characters.
#define SERVER_LOG(format, ...) \
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_NOTICE), "LOG: " format __VA_OPT__(,) __VA_ARGS__)

//-----------------------------------------------------------------------------
// Helpers
//-----------------------------------------------------------------------------

// The bits of an object, base or client id that hold the number (an id
// without them is none).
const unsigned int ID_MASK = 0x3FFFFFFF;

// Copies 'source' into 'dest' (of 'size' bytes): cut to fit, the rest of the
// buffer zeroed, always terminated. (Common.dll's safe_strcpy of the 1.1
// patch, which this server does not import.)
inline char* CopyTruncated(char* dest, int size, const char* source)
{
	strncpy(dest, source, size);
	dest[size - 1] = 0;
	return dest;
}

// The class bits of the Common.dll object classes (CObject::Class).
template <class T>
struct CObjectClassOf;

template <> struct CObjectClassOf<CSimple> { static const CObject::Class value = CObject::CSIMPLE_MASK; };
template <> struct CObjectClassOf<CProjectile> { static const CObject::Class value = CObject::CPROJECTILE_MASK; };
template <> struct CObjectClassOf<CMunition> { static const CObject::Class value = CObject::CMUNITION_MASK; };
template <> struct CObjectClassOf<CEqObj> { static const CObject::Class value = CObject::CEQOBJ_MASK; };
template <> struct CObjectClassOf<CShip> { static const CObject::Class value = CObject::CSHIP_OBJECT; };
template <> struct CObjectClassOf<CSolar> { static const CObject::Class value = CObject::CSOLAR_OBJECT; };
template <> struct CObjectClassOf<CLoot> { static const CObject::Class value = CObject::CLOOT_OBJECT; };
template <> struct CObjectClassOf<CBeam> { static const CObject::Class value = CObject::CBEAM_OBJECT; };
template <> struct CObjectClassOf<CGuided> { static const CObject::Class value = CObject::CGUIDED_OBJECT; };
template <> struct CObjectClassOf<CMine> { static const CObject::Class value = CObject::CMINE_OBJECT; };
template <> struct CObjectClassOf<CCounterMeasure> { static const CObject::Class value = CObject::CCOUNTERMEASURE_OBJECT; };

// The object as a T if it has T's class bits, else null; through a CBase
// (an object of the server), its CObject.
template <class T>
T* CObjectCast(CObject* object)
{
	const unsigned int bits = CObjectClassOf<T>::value;
	return object != nullptr && (object->objectClass & bits) == bits ? static_cast<T*>(object) : nullptr;
}

template <class T>
const T* CObjectCast(const CObject* object)
{
	return CObjectCast<T>(const_cast<CObject*>(object));
}

template <class T>
T* CObjectCast(CBase* base)
{
	return base != nullptr ? CObjectCast<T>(base->cobj) : nullptr;
}

//-----------------------------------------------------------------------------
// IServer.cpp
//-----------------------------------------------------------------------------

// The client interface and its chat half (Startup).
extern IClient* pClient;
extern IChatClient* pChatClient;

// The counters GetServerStats copies.
extern ServerStats serverStats;

// The file of the initial world (the startup ini's "initial_world"; a new
// single player game starts with it).
extern char initialWorld[MAX_PATH];

// The game time in seconds: the time the game started at (the time of the
// save game) and the time elapsed since.
double GetGameTime();

// The game time and the feelings of the reputation groups into a save game,
// and from a save game (the controllers are told).
void SaveGameTime(ISave* save);
void LoadGameTime(INI_Reader& ini);

// Takes a free reputation id (-1: all are taken), and gives one back.
void AllocReputationID(int& id);
void FreeReputationID(const int& id);

//-----------------------------------------------------------------------------
// ClientInterface.cpp
//-----------------------------------------------------------------------------

// The client DLL (SStartupInfo::clientDll) and its interfaces.
IClient* LoadClient(const char* dll);
void FreeClient(IClient* client);
IClient* GetClient();
IChatClient* GetChatClient();

//-----------------------------------------------------------------------------
// dlls.cpp
//-----------------------------------------------------------------------------

// Sends a message to every controller.
int SendControllerMessage(int message, const void* data);

// The controllers of the startup ini, once a frame (destroyed ones out,
// heartbeats, new ones in), and all of them destroyed.
void LoadControllers(const char* ini_file);
void UpdateControllers(float delta);
void ShutdownControllers();
bool IsController(const unsigned int& id);

//-----------------------------------------------------------------------------
// pubMisc.cpp
//-----------------------------------------------------------------------------

// Counts the timers of pub::SetTimer down and sends the messages of those
// that ran out.
void UpdateTimers(float delta);

//-----------------------------------------------------------------------------
// pubReputation.cpp
//-----------------------------------------------------------------------------

// Tells the clients about a changed reputation: every player in single
// player, else the given client.
void SendReputation(const int& vibe, unsigned int client);

//-----------------------------------------------------------------------------
// SrvMisc.cpp
//-----------------------------------------------------------------------------

// The cargo of a ship pub::SpaceObj::Create makes, as equipment numbered by
// 'maker' and appended to 'equipment': a pod on every cargo-pod hardpoint
// for each of the first two goods, or the goods as internal cargo.
void AddCargoToLoadout(const Archetype::Ship* ship, SubObjectID::EquipIdMaker& maker,
	const OwnerList<pub::SpaceObj::CargoDesc>& cargo, EquipDescVector& equipment);

//-----------------------------------------------------------------------------
// FLChatServer.cpp
//-----------------------------------------------------------------------------

// Tells a client about a change of its group (the chat client gets the type
// and the client concerned).
void SendGroupMessage(CHAT_ID to, BaseGroupMessage::Type type, CHAT_ID who);

// The same to every player.
void SendGroupMessageToAll(BaseGroupMessage::Type type, CHAT_ID who);

// Sends a formatted text to a client as chat in a chat style.
void SendChatText(unsigned short style, CHAT_ID to, const unsigned short* format, ...);

// The chat style (a text style of the client) of universe chat.
const unsigned short CHAT_STYLE_UNIVERSE = 0xD681;

//-----------------------------------------------------------------------------
// gf/BaseDB.cpp (the database itself: gf/BaseDB.h)
//-----------------------------------------------------------------------------

// The bases: made, updated once a frame, freed.
void StartupBases(unsigned int max_players);
void UpdateBases(float delta);
void ShutdownBases();

// Takes a client out of the base and the room it is in.
void RemoveClientFromBase(unsigned int client);

//-----------------------------------------------------------------------------
// Space/ServerSpace.cpp
//-----------------------------------------------------------------------------

// Space: made, updated once a frame, freed. Players may damage each other
// (allowPvP) as the startup says.
void StartupSpace(unsigned int max_players, bool allow_pvp);
void UpdateSpace(float delta);
void ShutdownSpace();
extern bool allowPvP;

// Takes a client out of the star system it is in.
void RemoveClientFromSpace(unsigned int client);

// The object of a space object id and the star system it is in (false: none);
// FindLiveObject also fails for an object that is dying; GetObjRW is null
// for one that is gone or dying.
bool FindObject(const unsigned int& id, GameObject*& object, StarSystem*& system);
bool FindLiveObject(unsigned int id, GameObject*& object, StarSystem*& system);
IObjRW* GetObjRW(unsigned int id);
StarSystem* FindStarSystem(unsigned int id);

// FindObject's object (null: none).
inline GameObject* FindGameObject(unsigned int id)
{
	GameObject* object;
	StarSystem* system;
	if (!FindObject(id, object, system))
	{
		object = nullptr;
	}
	return object;
}

// Forgets an object that goes away (the lookup's cache).
void ForgetObject(const unsigned int& id);

// The objects that are in no star system (between systems, or relocated to
// none), with the physics they come back with.
bool DestroyHomelessObject(GameObject* object);
bool TakeHomelessObject(GameObject* object, PhySys::CreateParms& parms);
void AddHomelessObject(GameObject* object, const PhySys::CreateParms& parms);

// The ships that are through a jump gate or hole; the controllers are told
// once a frame.
void AddJumpedShip(Ship* ship);
void RemoveJumpedShip(Ship* ship);

// Where a player's ship launches: the dock object and its terminal (0 / -1:
// none), the position and the orientation.
void GetLaunchPosition(unsigned int client, unsigned int& dock_object, int& dock_index, Vector& position,
	Quaternion& orientation);

//-----------------------------------------------------------------------------
// Space/StarSys.cpp
//-----------------------------------------------------------------------------

// What a client is told about an object that comes into its view.
void FillShipInfo(CShipCreateInfo& info, const CShip* ship);
void FillSolarInfo(CSolarCreateInfo& info, const CSolar* solar);
void FillLootInfo(FLPACKET_CREATELOOT_ITEM& info, const CLoot* loot);
void FillProjectileInfo(FLPACKET_CREATEMINE& info, const CProjectile* projectile);
void FillGuidedInfo(FLPACKET_CREATEGUIDED& info, const CGuided* guided);

#endif // SERVERINTERNAL_H
