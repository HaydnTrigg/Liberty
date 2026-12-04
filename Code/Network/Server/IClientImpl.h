#pragma once

#ifndef ICLIENTIMPL_H
#define ICLIENTIMPL_H

#include <Server/IClient.h>
#include <Server/IServer.h>

/*
 * IClientImpl.h
 *
 * The server's half of a network transport: the stand-in for the client that
 * Server.dll talks to. Every IClient call becomes a packet that is handed to
 * SendPacket (FLClientStub.cpp); every packet that comes from a client is
 * turned back into the IServer call it stands for (HandlePacket,
 * FLServerPacketHandler.cpp).
 *
 * The transport derives from IClientImpl and supplies what moves the packets
 * and keeps the connections: SendPacket, Startup, Shutdown, DispatchMsgs and
 * the CDPClientProxy__ functions (RemoteClient.dll over DirectPlay, RPCLocal.dll
 * through a queue in the process). It also defines g_pServer and
 * g_pChatServer, the server the packets of the clients go to.
 *
 * The class is not exported; its name is the one the community uses for
 * RemoteClient.dll's object. The shipped transports compile this code with
 * their own members appended to the class; IClientImpl itself is the part
 * they have in common.
 */

class CDAPacket;
class CDAPacketFactory;

extern IServer* g_pServer;
extern IChatServer* g_pChatServer;

class IClientImpl : public IClient, public IChatClient
{
public:
	IClientImpl() : factory(nullptr)
	{
	}

	// Executes a packet of the client 'client' on the server and releases it.
	void HandlePacket(unsigned int client, CDAPacket* packet);

	// IClient: each of these sends one packet (SendPacket takes it over).
	void Send_FLPACKET_COMMON_FIREWEAPON(unsigned int client, XFireWeaponInfo& info) override;
	void Send_FLPACKET_COMMON_ACTIVATEEQUIP(unsigned int client, XActivateEquip& info) override;
	void Send_FLPACKET_COMMON_ACTIVATECRUISE(unsigned int client, XActivateCruise& info) override;
	void Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(unsigned int client, XActivateThrusters& info) override;
	void Send_FLPACKET_COMMON_SETTARGET(unsigned int client, XSetTarget& info) override;
	void Send_FLPACKET_COMMON_TRACTOROBJECTS(unsigned int client, XTractorObjects& info) override;
	void Send_FLPACKET_COMMON_GOTRADELANE(unsigned int client, XGoTradelane& info) override;
	void Send_FLPACKET_COMMON_STOPTRADELANE(unsigned int client, unsigned int ship, unsigned int ring1, unsigned int ring2) override;
	void Send_FLPACKET_COMMON_JETTISONCARGO(unsigned int client, XJettisonCargo& info) override;
	void nullsub(unsigned int) override;
	void Send_FLPACKET_SERVER_LOGINRESPONSE(unsigned int client, FLPACKET_LOGINRESPONSE& info) override;
	void Send_FLPACKET_SERVER_CHARACTERINFO(unsigned int client, FLPACKET_CHARACTERINFO& info) override;
	void Send_FLPACKET_SERVER_CHARSELECTVERIFIED(unsigned int client, FLPACKET_CHARSELECTVERIFIED& info) override;
	void Send_FLPACKET_SERVER_SETSHIPARCH(unsigned int client, unsigned int arch_id) override;
	void Send_FLPACKET_SERVER_SETHULLSTATUS(unsigned int client, float status) override;
	void Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(unsigned int client, CollisionGroupList& groups) override;
	void Send_FLPACKET_SERVER_SETEQUIPMENT(unsigned int client, EquipDescVector& equipment) override;
	void Send_FLPACKET_SERVER_SETCARGO(unsigned int client, EquipDescVector& cargo) override;
	void Send_FLPACKET_SERVER_SETADDITEM(unsigned int client, unsigned int combined, const EquipDesc& item) override;
	void Send_FLPACKET_SERVER_SETREMOVEITEM(unsigned int client, unsigned int result, unsigned short id, unsigned int count) override;
	void Send_FLPACKET_SERVER_SETSTARTROOM(unsigned int client, unsigned int base, unsigned int room) override;
	void Send_FLPACKET_SERVER_GFDESTROYCHARACTER(unsigned int client, unsigned int room, unsigned int id) override;
	void Send_FLPACKET_SERVER_GFUPDATECHAR(unsigned int client, const CharacterProperties& character) override;
	void Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(unsigned int client, unsigned int room) override;
	void Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(unsigned int client, const ScriptBehavior& behavior) override;
	void Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(unsigned int client, unsigned int room, unsigned int id) override;
	void Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(unsigned int client, unsigned int room) override;
	void Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(unsigned int client, const AmbientScriptProperties& script) override;
	void Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(unsigned int client, unsigned int room, unsigned int id) override;
	void Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(unsigned int client, unsigned int room) override;
	void Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(unsigned int client, unsigned int base, unsigned int id) override;
	void Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(unsigned int client, const MissionVendorProperties& mission) override;
	void Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(unsigned int client, unsigned int base) override;
	void Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(unsigned int client, const MissionVendorAcceptance& acceptance) override;
	void Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(unsigned int client, unsigned int reason) override;
	void Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(unsigned int client, unsigned int base, unsigned int id) override;
	void Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(unsigned int client, const NewsBroadcastProperties& news) override;
	void Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(unsigned int client, unsigned int base) override;
	void Send_FLPACKET_SERVER_CREATESOLAR(unsigned int client, CSolarCreateInfo& info) override;
	void Send_FLPACKET_SERVER_CREATESHIP(unsigned int client, CShipCreateInfo& info) override;
	void Send_FLPACKET_SERVER_CREATELOOT(unsigned int client, FLPACKET_CREATELOOT& info) override;
	void Send_FLPACKET_SERVER_CREATEMINE(unsigned int client, FLPACKET_CREATEMINE& info) override;
	void Send_FLPACKET_SERVER_CREATEGUIDED(const unsigned int& client, FLPACKET_CREATEGUIDED& info) override;
	void Send_FLPACKET_SERVER_CREATECOUNTER(const unsigned int& client, FLPACKET_CREATECOUNTER& info) override;
	void Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(unsigned int client, FLPACKET_EXPLODEASTEROIDMINE& info) override;
	void Send_FLPACKET_SERVER_SETGUIDEDTARGET(unsigned int client, unsigned int arg1, unsigned int arg2, unsigned short arg3) override;
	void Send_FLPACKET_COMMON_UPDATEOBJECT(unsigned int client, SSPObjUpdateInfoSimple& info) override;
	void Send_FLPACKET_SERVER_DESTROYOBJECT(unsigned int client, FLPACKET_DESTROYOBJECT& info) override;
	void Send_FLPACKET_SERVER_ACTIVATEOBJECT(unsigned int client, FLPACKET_ACTIVATEOBJECT& info) override;
	void Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(unsigned int client, FLPACKET_SYSTEM_SWITCH_OUT& info) override;
	void Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(unsigned int client, FLPACKET_SYSTEM_SWITCH_IN& info) override;
	void Send_FLPACKET_SERVER_LAND(unsigned int client, FLPACKET_LAND& info) override;
	void Send_FLPACKET_SERVER_LAUNCH(unsigned int client, FLPACKET_LAUNCH& info) override;
	void Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(unsigned int client, bool response, unsigned int ship) override;
	void Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(unsigned int client, FLPACKET_REQUESTSPACESCRIPT& info) override;
	void Send_FLPACKET_SERVER_DAMAGEOBJECT(unsigned int client, unsigned int object, DamageList& damage) override;
	void Send_FLPACKET_SERVER_ITEMTRACTORED(unsigned int client, FLPACKET_ITEMTRACTORED& info) override;
	void Send_FLPACKET_SERVER_USE_ITEM(unsigned int client, FLPACKET_USEITEM& info) override;
	void Send_FLPACKET_SERVER_SETREPUTATION(unsigned int client, FLPACKET_SETREPUTATION& info) override;
	void Send_FLPACKET_SERVER_ADJUSTATTITUDE(unsigned int client, FLPACKET_ADJUSTATTITUDE& info) override;
	void Send_FLPACKET_SERVER_SENDCOMM(unsigned int client, unsigned int sender, unsigned int receiver, unsigned int voice, Costume costume, unsigned int name, unsigned int* lines, int line_count, unsigned int type, float radio_silence, bool global) override;
	void Send_FLPACKET_SERVER_SENDNNMESSAGE(unsigned int client, unsigned int message) override;
	void Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(const unsigned int& client, FLPACKET_SETMISSIONMESSAGE& info) override;
	void Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(const unsigned int& client, FLPACKET_REPLACEMISSIONOBJECTIVE& info) override;
	void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(const unsigned int& client, FLPACKET_SETMISSIONOBJECTIVES& info) override;
	void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(const unsigned int& client, FLPACKET_SETMISSIONOBJECTIVESTATE& info) override;
	void Send_FLPACKET_SERVER_MISSIONSAVEA(unsigned int client, unsigned int strid) override;
	void Send_FLPACKET_SERVER_MARKOBJ(const unsigned int& client, unsigned int object, unsigned int mark) override;
	void Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(const unsigned int& client, FLPACKET_CFGINTERFACENOTIFICATION& info) override;
	void Send_FLPACKET_SERVER_SETCASH(const unsigned int& client, unsigned int cash) override;
	void Send_FLPACKET_SERVER_SETNUMKILLS(const unsigned int& client, unsigned int kills) override;
	void Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(const unsigned int& client, unsigned int successes) override;
	void Send_FLPACKET_SERVER_SETMISSIONFAILURES(const unsigned int& client, unsigned int failures) override;
	void Send_FLPACKET_SERVER_LOADHINT(const unsigned int& client, const CostumeHint& hint) override;
	void Send_FLPACKET_SERVER_SETGROUPFEELINGS(unsigned int client, FLPACKET_SETGROUPFEELINGS& info) override;
	void Send_FLPACKET_SERVER_REQUEST_RETURNED(const unsigned int& client, unsigned int ship, unsigned int type, int response, int param) override;
	void Send_FLPACKET_SERVER_REPAIROBJECT(unsigned int client, FLPACKET_REPAIROBJECT& info) override;
	void Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(const unsigned int& client, unsigned int ship_id, EquipDescVector& cargo, unsigned char arg3) override;
	void Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(const unsigned int& client, unsigned int object, const EquipDesc& item) override;
	void Send_FLPACKET_SERVER_BURNFUSE(const unsigned int& client, FLPACKET_BURNFUSE& info) override;
	void Send_FLPACKET_SERVER_SET_CAMERA(const unsigned int& client, FLPACKET_SETCAMERA& info) override;
	void Send_FLPACKET_SERVER_REVERT_CAMERA(const unsigned int& client) override;
	void Send_FLPACKET_SERVER_SET_STORY_CUE(const unsigned int& client, const unsigned int& cue) override;
	void Send_FLPACKET_COMMON_SET_WEAPON_GROUP(unsigned int client, const std::string& groups) override;
	void Send_FLPACKET_COMMON_SET_VISITED_STATE(unsigned int client, const std::vector<VisitEntry>& visits) override;
	void Send_FLPACKET_COMMON_REQUEST_BEST_PATH(unsigned int client, const BestPath& path) override;
	void Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(unsigned int client, const PlayerStats& stats) override;
	void Send_FLPACKET_COMMON_POP_UP_DIALOG(unsigned int client, const FmtStr& title, const FmtStr& text, unsigned int buttons) override;
	void Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(unsigned int client, const std::vector<GroupPosition>& positions) override;
	void Send_FLPACKET_COMMON_SET_MISSION_LOG(unsigned int client, const MissionLogData& log) override;
	void Send_FLPACKET_COMMON_SET_INTERFACE_STATE(unsigned int client, int state) override;
	void Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(unsigned int client, int level) override;
	void Send_FLPACKET_SERVER_SETDIRECTIVE(const unsigned int& client, FLPACKET_SETDIRECTIVE& info) override;
	void PlayerInitiateTrade(unsigned int client, unsigned int target) override;
	void PlayerTradeTarget(unsigned int client, unsigned int accepted) override;
	void PlayerAcceptTrade(unsigned int client, unsigned int target, bool accept) override;
	void PlayerSetTradeMoney(unsigned int client, unsigned int target, unsigned int money) override;
	void PlayerAddTradeEquip(unsigned int client, unsigned int target, const EquipDesc& item) override;
	void PlayerRemoveTradeEquip(unsigned int client, unsigned int target, const EquipDesc& item) override;
	void PlayerRequestTrade(unsigned int client, unsigned int target) override;
	void PlayerStopTradeRequest(unsigned int client, unsigned int target) override;
	void Send_FLPACKET_SERVER_SCANNOTIFY(unsigned int client, unsigned int scanner, unsigned int good) override;
	void Send_FLPACKET_SERVER_PLAYERLIST(unsigned int client, const unsigned short* name, unsigned int player, char quiet) override;
	void PlayerIsLeavingServer(unsigned int client, unsigned int player) override;
	void Send_FLPACKET_SERVER_PLAYERLIST_2(unsigned int client) override;
	void Send_FLPACKET_SERVER_MISCOBJUPDATE_6(unsigned int client, unsigned int ship_id, unsigned int group_id) override;
	void Send_FLPACKET_SERVER_MISCOBJUPDATE_7(unsigned int client, unsigned int mission, unsigned int set_by) override;
	void Send_FLPACKET_SERVER_MISCOBJUPDATE(unsigned int client, const std::wstring& text) override;
	void Send_FLPACKET_SERVER_MISCOBJUPDATE_2(unsigned int client, unsigned int ship_id, unsigned int affiliation) override;
	void Send_FLPACKET_SERVER_MISCOBJUPDATE_3(unsigned int client, unsigned int player, unsigned int rank) override;
	void Send_FLPACKET_SERVER_MISCOBJUPDATE_4(unsigned int client, unsigned int player, unsigned int group_id) override;
	void Send_FLPACKET_SERVER_MISCOBJUPDATE_5(unsigned int client, unsigned int player, unsigned int system) override;
	void Send_FLPACKET_SERVER_MISCOBJUPDATE_8(unsigned int client, std::vector<unsigned int>& list) override;
	void Send_FLPACKET_SERVER_FORMATION_UPDATE(unsigned int client, unsigned int ship, Vector& offset) override;
	void Send_FLPACKET_SERVER_SET_MUSIC(unsigned int client, unsigned int space_music, unsigned int danger_music, unsigned int battle_music, unsigned int override_music, bool play_once, float cross_fade_duration) override;
	void Send_FLPACKET_SERVER_CANCEL_MUSIC(unsigned int client) override;
	void Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(unsigned int client, unsigned int sound) override;
	void DumpPacketStats(const char* file_name) override;

	// IChatClient: the message goes to the client to.id.
	void DispatchChat(CHAT_ID to, CHAT_ID from, unsigned long size, const void* rdl) override;

	CDAPacketFactory* factory;		// set by the transport's Startup
};

#endif // ICLIENTIMPL_H
