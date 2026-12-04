#pragma once

#ifndef ICLIENT_H
#define ICLIENT_H

#include "FLNetTypes.h"

/*
 * IClient.h
 *
 * The client as the server sees it: Server.dll calls these methods for a
 * client id. The game client (Freelancer.exe) implements them; the network
 * transports implement them as stand-ins that turn every call into a packet
 * for the real client (RPCLocal.dll in single player, RemoteClient.dll on a
 * multiplayer server), and RemoteServer.dll calls Freelancer.exe's
 * implementation (the exported object "Client") with what comes in.
 *
 * None of the methods is exported, so their names are not in any binary: the
 * names say which packet a call becomes (FLClientStub.cpp). The
 * order is that of the vtable and must not change. Server.dll, RPCLocal.dll
 * and RemoteClient.dll export the compiler generated members of IClient;
 * ICLIENT_DEC does that there.
 */

#ifndef ICLIENT_DEC
#if defined(SERVER_PRIVATE) || defined(RPCLOCAL_PRIVATE) || defined(REMOTECLIENT_PRIVATE)
#define ICLIENT_DEC __declspec(dllexport)
#else
#define ICLIENT_DEC
#endif
#endif

class AmbientScriptProperties;
class CDAPacket;
class CharacterProperties;
class MissionVendorAcceptance;
class MissionVendorProperties;
class NewsBroadcastProperties;
class ScriptBehavior;
struct CostumeHint;

class ICLIENT_DEC IClient
{
public:
	// Declared so that no move members are made (the exporting DLLs export
	// the constructor and the copy members only).
	IClient() = default;
	IClient(const IClient&) = default;
	IClient& operator=(const IClient&) = default;

	virtual void Send_FLPACKET_COMMON_FIREWEAPON(unsigned int client, XFireWeaponInfo& info) = 0;
	virtual void Send_FLPACKET_COMMON_ACTIVATEEQUIP(unsigned int client, XActivateEquip& info) = 0;
	virtual void Send_FLPACKET_COMMON_ACTIVATECRUISE(unsigned int client, XActivateCruise& info) = 0;
	virtual void Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(unsigned int client, XActivateThrusters& info) = 0;
	virtual void Send_FLPACKET_COMMON_SETTARGET(unsigned int client, XSetTarget& info) = 0;
	virtual void Send_FLPACKET_COMMON_TRACTOROBJECTS(unsigned int client, XTractorObjects& info) = 0;
	virtual void Send_FLPACKET_COMMON_GOTRADELANE(unsigned int client, XGoTradelane& info) = 0;
	virtual void Send_FLPACKET_COMMON_STOPTRADELANE(unsigned int client, unsigned int ship, unsigned int ring1, unsigned int ring2) = 0;
	virtual void Send_FLPACKET_COMMON_JETTISONCARGO(unsigned int client, XJettisonCargo& info) = 0;
	// A null packet disconnects the client: Server.dll sends one in a
	// multiplayer game when it detects a cheat or a request out of order.
	virtual void SendPacket(unsigned int client, CDAPacket* packet) = 0;
	virtual bool Startup(unsigned int, unsigned int) = 0;
	virtual void nullsub(unsigned int) = 0;
	virtual void Send_FLPACKET_SERVER_LOGINRESPONSE(unsigned int client, FLPACKET_LOGINRESPONSE& info) = 0;
	virtual void Send_FLPACKET_SERVER_CHARACTERINFO(unsigned int client, FLPACKET_CHARACTERINFO& info) = 0;
	virtual void Send_FLPACKET_SERVER_CHARSELECTVERIFIED(unsigned int client, FLPACKET_CHARSELECTVERIFIED& info) = 0;
	virtual void Shutdown() = 0;
	virtual int DispatchMsgs() = 0;
	virtual bool CDPClientProxy__Disconnect(unsigned int client) = 0;
	virtual unsigned int CDPClientProxy__GetSendQSize(unsigned int client) = 0;
	virtual unsigned int CDPClientProxy__GetSendQBytes(unsigned int client) = 0;
	virtual double CDPClientProxy__GetLinkSaturation(unsigned int client) = 0;
	virtual void Send_FLPACKET_SERVER_SETSHIPARCH(unsigned int client, unsigned int arch_id) = 0;
	virtual void Send_FLPACKET_SERVER_SETHULLSTATUS(unsigned int client, float status) = 0;
	virtual void Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(unsigned int client, CollisionGroupList& groups) = 0;
	virtual void Send_FLPACKET_SERVER_SETEQUIPMENT(unsigned int client, EquipDescVector& equipment) = 0;
	virtual void Send_FLPACKET_SERVER_SETCARGO(unsigned int client, EquipDescVector& cargo) = 0;
	virtual void Send_FLPACKET_SERVER_SETADDITEM(unsigned int client, unsigned int combined, const EquipDesc& item) = 0;
	virtual void Send_FLPACKET_SERVER_SETREMOVEITEM(unsigned int client, unsigned int result, unsigned short id, unsigned int count) = 0;
	virtual void Send_FLPACKET_SERVER_SETSTARTROOM(unsigned int client, unsigned int base, unsigned int room) = 0;
	virtual void Send_FLPACKET_SERVER_GFDESTROYCHARACTER(unsigned int client, unsigned int room, unsigned int id) = 0;
	virtual void Send_FLPACKET_SERVER_GFUPDATECHAR(unsigned int client, const CharacterProperties& character) = 0;
	virtual void Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(unsigned int client, unsigned int room) = 0;
	virtual void Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(unsigned int client, const ScriptBehavior& behavior) = 0;
	virtual void Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(unsigned int client, unsigned int room, unsigned int id) = 0;
	virtual void Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(unsigned int client, unsigned int room) = 0;
	virtual void Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(unsigned int client, const AmbientScriptProperties& script) = 0;
	virtual void Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(unsigned int client, unsigned int room, unsigned int id) = 0;
	virtual void Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(unsigned int client, unsigned int room) = 0;
	virtual void Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(unsigned int client, unsigned int base, unsigned int id) = 0;
	virtual void Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(unsigned int client, const MissionVendorProperties& mission) = 0;
	virtual void Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(unsigned int client, unsigned int base) = 0;
	virtual void Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(unsigned int client, const MissionVendorAcceptance& acceptance) = 0;
	virtual void Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(unsigned int client, unsigned int reason) = 0;
	virtual void Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(unsigned int client, unsigned int base, unsigned int id) = 0;
	virtual void Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(unsigned int client, const NewsBroadcastProperties& news) = 0;
	virtual void Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(unsigned int client, unsigned int base) = 0;
	virtual void Send_FLPACKET_SERVER_CREATESOLAR(unsigned int client, CSolarCreateInfo& info) = 0;
	virtual void Send_FLPACKET_SERVER_CREATESHIP(unsigned int client, CShipCreateInfo& info) = 0;
	virtual void Send_FLPACKET_SERVER_CREATELOOT(unsigned int client, FLPACKET_CREATELOOT& info) = 0;
	virtual void Send_FLPACKET_SERVER_CREATEMINE(unsigned int client, FLPACKET_CREATEMINE& info) = 0;
	virtual void Send_FLPACKET_SERVER_CREATEGUIDED(const unsigned int& client, FLPACKET_CREATEGUIDED& info) = 0;
	virtual void Send_FLPACKET_SERVER_CREATECOUNTER(const unsigned int& client, FLPACKET_CREATECOUNTER& info) = 0;
	virtual void Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(unsigned int client, FLPACKET_EXPLODEASTEROIDMINE& info) = 0;
	virtual void Send_FLPACKET_SERVER_SETGUIDEDTARGET(unsigned int client, unsigned int arg1, unsigned int arg2, unsigned short arg3) = 0;
	virtual void Send_FLPACKET_COMMON_UPDATEOBJECT(unsigned int client, SSPObjUpdateInfoSimple& info) = 0;
	virtual void Send_FLPACKET_SERVER_DESTROYOBJECT(unsigned int client, FLPACKET_DESTROYOBJECT& info) = 0;
	virtual void Send_FLPACKET_SERVER_ACTIVATEOBJECT(unsigned int client, FLPACKET_ACTIVATEOBJECT& info) = 0;
	virtual void Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(unsigned int client, FLPACKET_SYSTEM_SWITCH_OUT& info) = 0;
	virtual void Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(unsigned int client, FLPACKET_SYSTEM_SWITCH_IN& info) = 0;
	virtual void Send_FLPACKET_SERVER_LAND(unsigned int client, FLPACKET_LAND& info) = 0;
	virtual void Send_FLPACKET_SERVER_LAUNCH(unsigned int client, FLPACKET_LAUNCH& info) = 0;
	virtual void Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(unsigned int client, bool response, unsigned int ship) = 0;
	virtual void Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(unsigned int client, FLPACKET_REQUESTSPACESCRIPT& info) = 0;
	virtual void Send_FLPACKET_SERVER_DAMAGEOBJECT(unsigned int client, unsigned int object, DamageList& damage) = 0;
	virtual void Send_FLPACKET_SERVER_ITEMTRACTORED(unsigned int client, FLPACKET_ITEMTRACTORED& info) = 0;
	virtual void Send_FLPACKET_SERVER_USE_ITEM(unsigned int client, FLPACKET_USEITEM& info) = 0;
	virtual void Send_FLPACKET_SERVER_SETREPUTATION(unsigned int client, FLPACKET_SETREPUTATION& info) = 0;
	virtual void Send_FLPACKET_SERVER_ADJUSTATTITUDE(unsigned int client, FLPACKET_ADJUSTATTITUDE& info) = 0;
	// 'costume' is passed by value (0x34 bytes on the stack).
	virtual void Send_FLPACKET_SERVER_SENDCOMM(unsigned int client, unsigned int sender, unsigned int receiver, unsigned int voice, Costume costume, unsigned int name, unsigned int* lines, int line_count, unsigned int type, float radio_silence, bool global) = 0;
	virtual void Send_FLPACKET_SERVER_SENDNNMESSAGE(unsigned int client, unsigned int message) = 0;
	virtual void Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(const unsigned int& client, FLPACKET_SETMISSIONMESSAGE& info) = 0;
	virtual void Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(const unsigned int& client, FLPACKET_REPLACEMISSIONOBJECTIVE& info) = 0;
	virtual void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(const unsigned int& client, FLPACKET_SETMISSIONOBJECTIVES& info) = 0;
	virtual void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(const unsigned int& client, FLPACKET_SETMISSIONOBJECTIVESTATE& info) = 0;
	virtual void Send_FLPACKET_SERVER_MISSIONSAVEA(unsigned int client, unsigned int strid) = 0;
	virtual void Send_FLPACKET_SERVER_MARKOBJ(const unsigned int& client, unsigned int object, unsigned int mark) = 0;
	virtual void Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(const unsigned int& client, FLPACKET_CFGINTERFACENOTIFICATION& info) = 0;
	virtual void Send_FLPACKET_SERVER_SETCASH(const unsigned int& client, unsigned int cash) = 0;
	virtual void Send_FLPACKET_SERVER_SETNUMKILLS(const unsigned int& client, unsigned int kills) = 0;
	virtual void Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(const unsigned int& client, unsigned int successes) = 0;
	virtual void Send_FLPACKET_SERVER_SETMISSIONFAILURES(const unsigned int& client, unsigned int failures) = 0;
	virtual void Send_FLPACKET_SERVER_LOADHINT(const unsigned int& client, const CostumeHint& hint) = 0;
	virtual void Send_FLPACKET_SERVER_SETGROUPFEELINGS(unsigned int client, FLPACKET_SETGROUPFEELINGS& info) = 0;
	virtual void Send_FLPACKET_SERVER_REQUEST_RETURNED(const unsigned int& client, unsigned int ship, unsigned int type, int response, int param) = 0;
	virtual void Send_FLPACKET_SERVER_REPAIROBJECT(unsigned int client, FLPACKET_REPAIROBJECT& info) = 0;
	virtual void Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(const unsigned int& client, unsigned int ship_id, EquipDescVector& cargo, unsigned char arg3) = 0;
	virtual void Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(const unsigned int& client, unsigned int object, const EquipDesc& item) = 0;
	virtual void Send_FLPACKET_SERVER_BURNFUSE(const unsigned int& client, FLPACKET_BURNFUSE& info) = 0;
	virtual void Send_FLPACKET_SERVER_SET_CAMERA(const unsigned int& client, FLPACKET_SETCAMERA& info) = 0;
	virtual void Send_FLPACKET_SERVER_REVERT_CAMERA(const unsigned int& client) = 0;
	virtual void Send_FLPACKET_SERVER_SET_STORY_CUE(const unsigned int& client, const unsigned int& cue) = 0;
	virtual void Send_FLPACKET_COMMON_SET_WEAPON_GROUP(unsigned int client, const std::string& groups) = 0;
	virtual void Send_FLPACKET_COMMON_SET_VISITED_STATE(unsigned int client, const std::vector<VisitEntry>& visits) = 0;
	virtual void Send_FLPACKET_COMMON_REQUEST_BEST_PATH(unsigned int client, const BestPath& path) = 0;
	virtual void Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(unsigned int client, const PlayerStats& stats) = 0;
	virtual void Send_FLPACKET_COMMON_POP_UP_DIALOG(unsigned int client, const FmtStr& title, const FmtStr& text, unsigned int buttons) = 0;
	virtual void Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(unsigned int client, const std::vector<GroupPosition>& positions) = 0;
	virtual void Send_FLPACKET_COMMON_SET_MISSION_LOG(unsigned int client, const MissionLogData& log) = 0;
	virtual void Send_FLPACKET_COMMON_SET_INTERFACE_STATE(unsigned int client, int state) = 0;
	virtual void Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(unsigned int client, int level) = 0;
	virtual void Send_FLPACKET_SERVER_SETDIRECTIVE(const unsigned int& client, FLPACKET_SETDIRECTIVE& info) = 0;
	virtual void PlayerInitiateTrade(unsigned int client, unsigned int target) = 0;
	virtual void PlayerTradeTarget(unsigned int client, unsigned int accepted) = 0;
	virtual void PlayerAcceptTrade(unsigned int client, unsigned int target, bool accept) = 0;
	virtual void PlayerSetTradeMoney(unsigned int client, unsigned int target, unsigned int money) = 0;
	virtual void PlayerAddTradeEquip(unsigned int client, unsigned int target, const EquipDesc& item) = 0;
	virtual void PlayerRemoveTradeEquip(unsigned int client, unsigned int target, const EquipDesc& item) = 0;
	virtual void PlayerRequestTrade(unsigned int client, unsigned int target) = 0;
	virtual void PlayerStopTradeRequest(unsigned int client, unsigned int target) = 0;
	virtual void Send_FLPACKET_SERVER_SCANNOTIFY(unsigned int client, unsigned int scanner, unsigned int good) = 0;
	virtual void Send_FLPACKET_SERVER_PLAYERLIST(unsigned int client, const unsigned short* name, unsigned int player, char quiet) = 0;
	virtual void PlayerIsLeavingServer(unsigned int client, unsigned int player) = 0;
	virtual void Send_FLPACKET_SERVER_PLAYERLIST_2(unsigned int client) = 0;
	virtual void Send_FLPACKET_SERVER_MISCOBJUPDATE_6(unsigned int client, unsigned int ship_id, unsigned int group_id) = 0;
	virtual void Send_FLPACKET_SERVER_MISCOBJUPDATE_7(unsigned int client, unsigned int mission, unsigned int set_by) = 0;
	virtual void Send_FLPACKET_SERVER_MISCOBJUPDATE(unsigned int client, const std::wstring& text) = 0;
	virtual void Send_FLPACKET_SERVER_MISCOBJUPDATE_2(unsigned int client, unsigned int ship_id, unsigned int affiliation) = 0;
	virtual void Send_FLPACKET_SERVER_MISCOBJUPDATE_3(unsigned int client, unsigned int player, unsigned int rank) = 0;
	virtual void Send_FLPACKET_SERVER_MISCOBJUPDATE_4(unsigned int client, unsigned int player, unsigned int group_id) = 0;
	virtual void Send_FLPACKET_SERVER_MISCOBJUPDATE_5(unsigned int client, unsigned int player, unsigned int system) = 0;
	virtual void Send_FLPACKET_SERVER_MISCOBJUPDATE_8(unsigned int client, std::vector<unsigned int>& list) = 0;
	virtual void Send_FLPACKET_SERVER_FORMATION_UPDATE(unsigned int client, unsigned int ship, Vector& offset) = 0;
	virtual void Send_FLPACKET_SERVER_SET_MUSIC(unsigned int client, unsigned int space_music, unsigned int danger_music, unsigned int battle_music, unsigned int override_music, bool play_once, float cross_fade_duration) = 0;
	virtual void Send_FLPACKET_SERVER_CANCEL_MUSIC(unsigned int client) = 0;
	virtual void Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(unsigned int client, unsigned int sound) = 0;
	virtual void DumpPacketStats(const char* file_name) = 0;
};

// The chat half of the client.
struct IChatClient
{
	virtual void DispatchChat(CHAT_ID to, CHAT_ID from, unsigned long size, const void* rdl) = 0;
};

// What a module with a client implementation exports by these names, as C
// functions, for GetProcAddress: Freelancer.exe, RPCLocal.dll,
// RemoteClient.dll. (They also export their client object as "Client".)
// Server.dll loads the DLL SStartupInfo::clientDll names and asks it.
extern "C"
{
	typedef IClient* (*GetClientInterfaceProc)();			// "GetClientInterface"
	typedef IChatClient* (*GetChatClientInterfaceProc)();	// "GetChatClientInterface"
}

#endif // ICLIENT_H
