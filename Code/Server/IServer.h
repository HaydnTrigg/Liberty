#pragma once

#ifndef ISERVER_H
#define ISERVER_H

#include <list>
#include <string>
#include <vector>

/*
 * IServer.h
 *
 * The game server as its client sees it. Server.dll implements IServer for
 * real; the network transports implement it as stand-ins that turn every
 * call into a packet for the real one: RPCLocal.dll in single player,
 * RemoteServer.dll on a client of a multiplayer game. RemoteClient.dll, the
 * server's end of a multiplayer game, calls Server.dll's implementation.
 *
 * All four name their implementation IServerImpl and export its members, so
 * the class is declared here once: ISERVERIMPL_DEC exports it from the
 * libraries that implement it and imports Server.dll's everywhere else.
 * Their objects are all IServerImpl's 12 bytes.
 *
 * The order of the virtual functions is that of the shipped vtables, less
 * TradeResponse (removed: nothing called it); the structures the calls pass
 * are in <Server/FLNetTypes.h>.
 */

#ifndef ISERVERIMPL_DEC
#if defined(SERVER_PRIVATE) || defined(RPCLOCAL_PRIVATE) || defined(REMOTESERVER_PRIVATE)
#define ISERVERIMPL_DEC __declspec(dllexport)
#else
#define ISERVERIMPL_DEC __declspec(dllimport)
#endif
#endif

class CDAPacket;
class CDAPacketFactory;
class CDAPCharacterInfo;
class CDAPDamageSpaceObj;
class IClient;
class Vector;
class EquipDescList;
struct EquipDesc;
struct CollisionGroupDesc;
struct CHARACTER_ID;
struct CHAT_ID;

struct SLoginInfo;
struct SCreateCharacterInfo;
struct SGFGoodBuyInfo;
struct SGFGoodSellInfo;
struct SGFGoodVaporizedInfo;
struct SSPObjUpdateInfo;
struct SSPMunitionCollisionInfo;
struct SSPBadLandsObjCollisionInfo;
struct SSPObjCollisionInfo;
struct SSPUseItem;

struct XFireWeaponInfo;
struct XActivateEquip;
struct XActivateCruise;
struct XActivateThrusters;
struct XSetTarget;
struct XTractorObjects;
struct XGoTradelane;
struct XJettisonCargo;
struct XSetManeuver;
struct VisitEntry;
struct BestPath;
struct MissionLogData;

// The values of these are not known; they travel as 32 bit numbers.
enum EFLConnection : int
{
};

enum InvincibilityReason : int
{
	INVINCIBILITY_DOCKING = 2,			// on its way into a dock, a gate or a hole
	INVINCIBILITY_CUT_SCENE = 5,		// while a cut scene's camera is the client's view
};

enum CommResult : int
{
};

// Parameters of IServer::Startup.
struct SStartupInfo
{
	char clientDll[260];		// the DLL with the client interface (the transport)
	char iniPath[260];
	int maxPlayers;
	int port;
	bool allowPvp;
	bool allowNewPlayers;
	bool multipleCharacters;	// an account may play several characters at once, one per client
};

// The server's counters (IServerImpl::GetServerStats).
struct ServerStats
{
	unsigned int players;			// players in the game now
	unsigned int logins;
	unsigned int logouts;
	unsigned int failedLogins;
	unsigned int deaths;
	unsigned int unknown14;
	unsigned int unknown18;
	unsigned int abortedMissions;
	unsigned int unknown20;
	unsigned int unknown24;
	unsigned int unknown28;
};

class IServer
{
public:
	virtual void FireWeapon(unsigned int client, const XFireWeaponInfo& info) = 0;
	virtual void ActivateEquip(unsigned int client, const XActivateEquip& info) = 0;
	virtual void ActivateCruise(unsigned int client, const XActivateCruise& info) = 0;
	virtual void ActivateThrusters(unsigned int client, const XActivateThrusters& info) = 0;
	virtual void SetTarget(unsigned int client, const XSetTarget& info) = 0;
	virtual void TractorObjects(unsigned int client, const XTractorObjects& info) = 0;
	virtual void GoTradelane(unsigned int client, const XGoTradelane& info) = 0;
	virtual void StopTradelane(unsigned int client, unsigned int ship, unsigned int ring1, unsigned int ring2) = 0;
	virtual void JettisonCargo(unsigned int client, const XJettisonCargo& info) = 0;
	virtual bool Startup(const SStartupInfo& info) = 0;
	virtual void Shutdown() = 0;
	virtual int Update() = 0;
	virtual void ElapseTime(float seconds) = 0;
	virtual void SetActiveConnection(EFLConnection connection) = 0;
	virtual bool SwapConnections(EFLConnection a, EFLConnection b) = 0;
	virtual void Connect(const char* address, unsigned short* password) = 0;
	virtual void DisConnect(unsigned int client, EFLConnection connection) = 0;
	virtual void OnConnect(unsigned int client) = 0;
	virtual void Login(const SLoginInfo& info, unsigned int client) = 0;
	virtual void CharacterInfoReq(unsigned int client, bool) = 0;
	virtual void CharacterSelect(const CHARACTER_ID& id, unsigned int client) = 0;
	virtual void NewCharacterInfoReq(unsigned int client) = 0;
	virtual void CreateNewCharacter(const SCreateCharacterInfo& info, unsigned int client) = 0;
	virtual void DestroyCharacter(const CHARACTER_ID& id, unsigned int client) = 0;
	virtual void CharacterSkipAutosave(unsigned int client) = 0;
	virtual void ReqShipArch(unsigned int arch_id, unsigned int client) = 0;
	virtual void ReqHullStatus(float status, unsigned int client) = 0;
	virtual void ReqCollisionGroups(const std::list<CollisionGroupDesc>& groups, unsigned int client) = 0;
	virtual void ReqEquipment(const EquipDescList& equipment, unsigned int client) = 0;
	virtual void ReqCargo(const EquipDescList& cargo, unsigned int client) = 0;
	virtual void ReqAddItem(unsigned int good_id, const char* hardpoint, int count, float status, bool mounted, unsigned int client) = 0;
	virtual void ReqRemoveItem(unsigned short slot_id, int count, unsigned int client) = 0;
	virtual void ReqModifyItem(unsigned short slot_id, const char* hardpoint, int count, float status, bool mounted, unsigned int client) = 0;
	virtual void ReqSetCash(int cash, unsigned int client) = 0;
	virtual void ReqChangeCash(int delta, unsigned int client) = 0;
	virtual void BaseEnter(unsigned int base_id, unsigned int client) = 0;
	virtual void BaseExit(unsigned int base_id, unsigned int client) = 0;
	virtual void LocationEnter(unsigned int location_id, unsigned int client) = 0;
	virtual void LocationExit(unsigned int location_id, unsigned int client) = 0;
	virtual void BaseInfoRequest(unsigned int, unsigned int, bool) = 0;
	virtual void LocationInfoRequest(unsigned int, unsigned int, bool) = 0;
	virtual void GFObjSelect(unsigned int, unsigned int) = 0;
	virtual void GFGoodVaporized(const SGFGoodVaporizedInfo& info, unsigned int client) = 0;
	virtual void MissionResponse(unsigned int, unsigned long, bool, unsigned int client) = 0;
	virtual void GFGoodBuy(const SGFGoodBuyInfo& info, unsigned int client) = 0;
	virtual void GFGoodSell(const SGFGoodSellInfo& info, unsigned int client) = 0;
	virtual void SystemSwitchOutComplete(unsigned int ship, unsigned int client) = 0;
	virtual void PlayerLaunch(unsigned int ship, unsigned int client) = 0;
	virtual void LaunchComplete(unsigned int base_id, unsigned int ship) = 0;
	virtual void JumpInComplete(unsigned int system_id, unsigned int ship) = 0;
	virtual void Hail(unsigned int, unsigned int, unsigned int) = 0;
	virtual void SPObjUpdate(const SSPObjUpdateInfo& info, unsigned int client) = 0;
	virtual void SPMunitionCollision(const SSPMunitionCollisionInfo& info, unsigned int client) = 0;
	virtual void SPBadLandsObjCollision(const SSPBadLandsObjCollisionInfo& info, unsigned int client) = 0;
	virtual void SPObjCollision(const SSPObjCollisionInfo& info, unsigned int client) = 0;
	virtual void SPRequestUseItem(const SSPUseItem& info, unsigned int client) = 0;
	virtual void SPRequestInvincibility(unsigned int ship, bool enable, InvincibilityReason reason, unsigned int client) = 0;
	virtual void SaveGame(const CHARACTER_ID& id, const unsigned short* description, unsigned int client) = 0;
	virtual void MissionSaveB(unsigned int client, unsigned long) = 0;
	virtual void RequestEvent(int type, unsigned int ship, unsigned int target, unsigned int, unsigned long, unsigned int client) = 0;
	virtual void RequestCancel(int type, unsigned int ship, unsigned int, unsigned long, unsigned int client) = 0;
	virtual void MineAsteroid(unsigned int system_id, const Vector& pos, unsigned int crate_id, unsigned int loot_id, unsigned int count, unsigned int client) = 0;
	virtual void CommComplete(unsigned int, unsigned int, unsigned int, CommResult result) = 0;
	virtual void RequestCreateShip(unsigned int client) = 0;
	virtual void SPScanCargo(const unsigned int&, const unsigned int&, unsigned int client) = 0;
	virtual void SetManeuver(unsigned int client, const XSetManeuver& info) = 0;
	virtual void InterfaceItemUsed(unsigned int, unsigned int) = 0;
	virtual void AbortMission(unsigned int client, unsigned int) = 0;
	virtual void RTCDone(unsigned int, unsigned int) = 0;
	virtual void SetWeaponGroup(unsigned int client, const std::string& groups) = 0;
	virtual void SetVisitedState(unsigned int client, const std::vector<VisitEntry>& visits) = 0;
	virtual void RequestBestPath(unsigned int client, const BestPath& request) = 0;
	virtual void RequestPlayerStats(unsigned int client) = 0;
	virtual void PopUpDialog(unsigned int client, unsigned int button) = 0;
	virtual void RequestGroupPositions(unsigned int client) = 0;
	virtual void SetMissionLog(unsigned int client, const MissionLogData& log) = 0;
	virtual void SetInterfaceState(unsigned int client, int state) = 0;
	virtual void RequestRankLevel(unsigned int client) = 0;
	virtual void InitiateTrade(unsigned int client, unsigned int target) = 0;
	virtual void TerminateTrade(unsigned int client, int accepted) = 0;
	virtual void AcceptTrade(unsigned int client, bool accept) = 0;
	virtual void SetTradeMoney(unsigned int client, unsigned long money) = 0;
	virtual void AddTradeEquip(unsigned int client, const EquipDesc& item) = 0;
	virtual void DelTradeEquip(unsigned int client, const EquipDesc& item) = 0;
	virtual void RequestTrade(unsigned int client, unsigned int target) = 0;
	virtual void StopTradeRequest(unsigned int client) = 0;
	virtual void ReqDifficultyScale(float scale, unsigned int client) = 0;
	virtual unsigned int GetServerID() = 0;
	virtual const char* GetServerSig() = 0;
	virtual void DumpPacketStats(const char* file_name) = 0;
	virtual void Dock(const unsigned int&, const unsigned int&) = 0;
};

class IChatServer
{
public:
	virtual void SubmitChat(CHAT_ID from, unsigned long size, const void* rdl, CHAT_ID to, int) = 0;
};

struct ISERVERIMPL_DEC IServerImpl : public IServer, public IChatServer
{
	IServerImpl() : factory(nullptr)
	{
	}

	// Declared so that no move members are made (the exporting DLLs export
	// the copy members only).
	IServerImpl(const IServerImpl&) = default;
	IServerImpl& operator=(const IServerImpl&) = default;

	// The transports: executes a packet that came from the server on the
	// client (RPCLocal.dll, RemoteServer.dll).
	void HandlePacket(CDAPacket* packet);
	bool HandleCharacterInfo(CDAPCharacterInfo* packet, IClient* client, unsigned int client_id);
	bool HandleDamageObject(CDAPDamageSpaceObj* packet, IClient* client, unsigned int client_id);

	// Server.dll (and RPCLocal.dll): a copy of the server's counters.
	void GetServerStats(ServerStats& stats);

	// IServer
	virtual void FireWeapon(unsigned int client, const XFireWeaponInfo& info);
	virtual void ActivateEquip(unsigned int client, const XActivateEquip& info);
	virtual void ActivateCruise(unsigned int client, const XActivateCruise& info);
	virtual void ActivateThrusters(unsigned int client, const XActivateThrusters& info);
	virtual void SetTarget(unsigned int client, const XSetTarget& info);
	virtual void TractorObjects(unsigned int client, const XTractorObjects& info);
	virtual void GoTradelane(unsigned int client, const XGoTradelane& info);
	virtual void StopTradelane(unsigned int client, unsigned int ship, unsigned int ring1, unsigned int ring2);
	virtual void JettisonCargo(unsigned int client, const XJettisonCargo& info);
	virtual bool Startup(const SStartupInfo& info);
	virtual void Shutdown();
	virtual int Update();
	virtual void ElapseTime(float seconds);
	virtual void SetActiveConnection(EFLConnection connection);
	virtual bool SwapConnections(EFLConnection a, EFLConnection b);
	virtual void Connect(const char* address, unsigned short* password);
	virtual void DisConnect(unsigned int client, EFLConnection connection);
	virtual void OnConnect(unsigned int client);
	virtual void Login(const SLoginInfo& info, unsigned int client);
	virtual void CharacterInfoReq(unsigned int client, bool);
	virtual void CharacterSelect(const CHARACTER_ID& id, unsigned int client);
	virtual void NewCharacterInfoReq(unsigned int client);
	virtual void CreateNewCharacter(const SCreateCharacterInfo& info, unsigned int client);
	virtual void DestroyCharacter(const CHARACTER_ID& id, unsigned int client);
	virtual void CharacterSkipAutosave(unsigned int client);
	virtual void ReqShipArch(unsigned int arch_id, unsigned int client);
	virtual void ReqHullStatus(float status, unsigned int client);
	virtual void ReqCollisionGroups(const std::list<CollisionGroupDesc>& groups, unsigned int client);
	virtual void ReqEquipment(const EquipDescList& equipment, unsigned int client);
	virtual void ReqCargo(const EquipDescList& cargo, unsigned int client);
	virtual void ReqAddItem(unsigned int good_id, const char* hardpoint, int count, float status, bool mounted, unsigned int client);
	virtual void ReqRemoveItem(unsigned short slot_id, int count, unsigned int client);
	virtual void ReqModifyItem(unsigned short slot_id, const char* hardpoint, int count, float status, bool mounted, unsigned int client);
	virtual void ReqSetCash(int cash, unsigned int client);
	virtual void ReqChangeCash(int delta, unsigned int client);
	virtual void BaseEnter(unsigned int base_id, unsigned int client);
	virtual void BaseExit(unsigned int base_id, unsigned int client);
	virtual void LocationEnter(unsigned int location_id, unsigned int client);
	virtual void LocationExit(unsigned int location_id, unsigned int client);
	virtual void BaseInfoRequest(unsigned int, unsigned int, bool);
	virtual void LocationInfoRequest(unsigned int, unsigned int, bool);
	virtual void GFObjSelect(unsigned int, unsigned int);
	virtual void GFGoodVaporized(const SGFGoodVaporizedInfo& info, unsigned int client);
	virtual void MissionResponse(unsigned int, unsigned long, bool, unsigned int client);
	virtual void GFGoodBuy(const SGFGoodBuyInfo& info, unsigned int client);
	virtual void GFGoodSell(const SGFGoodSellInfo& info, unsigned int client);
	virtual void SystemSwitchOutComplete(unsigned int ship, unsigned int client);
	virtual void PlayerLaunch(unsigned int ship, unsigned int client);
	virtual void LaunchComplete(unsigned int base_id, unsigned int ship);
	virtual void JumpInComplete(unsigned int system_id, unsigned int ship);
	virtual void Hail(unsigned int, unsigned int, unsigned int);
	virtual void SPObjUpdate(const SSPObjUpdateInfo& info, unsigned int client);
	virtual void SPMunitionCollision(const SSPMunitionCollisionInfo& info, unsigned int client);
	virtual void SPBadLandsObjCollision(const SSPBadLandsObjCollisionInfo& info, unsigned int client);
	virtual void SPObjCollision(const SSPObjCollisionInfo& info, unsigned int client);
	virtual void SPRequestUseItem(const SSPUseItem& info, unsigned int client);
	virtual void SPRequestInvincibility(unsigned int ship, bool enable, InvincibilityReason reason, unsigned int client);
	virtual void SaveGame(const CHARACTER_ID& id, const unsigned short* description, unsigned int client);
	virtual void MissionSaveB(unsigned int client, unsigned long);
	virtual void RequestEvent(int type, unsigned int ship, unsigned int target, unsigned int, unsigned long, unsigned int client);
	virtual void RequestCancel(int type, unsigned int ship, unsigned int, unsigned long, unsigned int client);
	virtual void MineAsteroid(unsigned int system_id, const Vector& pos, unsigned int crate_id, unsigned int loot_id, unsigned int count, unsigned int client);
	virtual void CommComplete(unsigned int, unsigned int, unsigned int, CommResult result);
	virtual void RequestCreateShip(unsigned int client);
	virtual void SPScanCargo(const unsigned int&, const unsigned int&, unsigned int client);
	virtual void SetManeuver(unsigned int client, const XSetManeuver& info);
	virtual void InterfaceItemUsed(unsigned int, unsigned int);
	virtual void AbortMission(unsigned int client, unsigned int);
	virtual void RTCDone(unsigned int, unsigned int);
	virtual void SetWeaponGroup(unsigned int client, const std::string& groups);
	virtual void SetVisitedState(unsigned int client, const std::vector<VisitEntry>& visits);
	virtual void RequestBestPath(unsigned int client, const BestPath& request);
	virtual void RequestPlayerStats(unsigned int client);
	virtual void PopUpDialog(unsigned int client, unsigned int button);
	virtual void RequestGroupPositions(unsigned int client);
	virtual void SetMissionLog(unsigned int client, const MissionLogData& log);
	virtual void SetInterfaceState(unsigned int client, int state);
	virtual void RequestRankLevel(unsigned int client);
	virtual void InitiateTrade(unsigned int client, unsigned int target);
	virtual void TerminateTrade(unsigned int client, int accepted);
	virtual void AcceptTrade(unsigned int client, bool accept);
	virtual void SetTradeMoney(unsigned int client, unsigned long money);
	virtual void AddTradeEquip(unsigned int client, const EquipDesc& item);
	virtual void DelTradeEquip(unsigned int client, const EquipDesc& item);
	virtual void RequestTrade(unsigned int client, unsigned int target);
	virtual void StopTradeRequest(unsigned int client);
	virtual void ReqDifficultyScale(float scale, unsigned int client);
	virtual unsigned int GetServerID();
	virtual const char* GetServerSig();
	virtual void DumpPacketStats(const char* file_name);
	virtual void Dock(const unsigned int&, const unsigned int&);

	// Hands a packet to the transport (the last slot of the IServer vtable;
	// Server.dll's does nothing).
	virtual void PushToServer(CDAPacket* packet);

	// IChatServer
	virtual void SubmitChat(CHAT_ID from, unsigned long size, const void* rdl, CHAT_ID to, int);

	CDAPacketFactory* factory;		// the transports' packet factory; unused in Server.dll
};

// What a module with a server implementation exports by these names, as C
// functions, for GetProcAddress: Server.dll, RPCLocal.dll, RemoteServer.dll.
// (They also export their IServerImpl object as "Server".)
extern "C"
{
	typedef IServer* (*GetServerInterfaceProc)();			// "GetServerInterface"
	typedef IChatServer* (*GetChatServerInterfaceProc)();	// "GetChatServerInterface"
}

#endif // ISERVER_H
