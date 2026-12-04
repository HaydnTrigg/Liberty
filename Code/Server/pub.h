#pragma once

#ifndef PUB_H
#define PUB_H

#include <string>
#include <vector>

#include <x86math/3dMath.h>

#include <Common/AIOps.h>
#include <Common/CharacterDescriptions.h>
#include <Common/Costume.h>
#include <Common/EquipDescVector.h>
#include <Common/FmtStr.h>
#include <Common/ID_String.h>
#include <Common/MetaList.h>
#include <Common/TString.h>

#include "Server.h"

/*
 * pub.h
 *
 * The server API of the game's content (the mission scripts in Content.dll
 * and the other controllers): objects in space (pub::SpaceObj), players
 * (pub::Player), systems and zones, bases (pub::GF, pub::Market), the AI,
 * reputations, sounds, timers and the controllers themselves. The functions
 * return 0 on success, -2 when something is not found, -4 for a bad
 * argument, unless they say otherwise.
 */

class INI_Reader;
struct BestPath;
struct CostumeHint;
struct IFileSystem;
struct PlayerStats;
struct SetpointProperties;
struct HINSTANCE__;

template <class T>
class weighted_vector;

// How an object goes (pub::SpaceObj::Destroy).
enum DestroyType : int
{
	VANISH = 0,
	FUSE = 1,
};

// The results and options of the API functions (the enumerators are not
// known).
enum EQUIPMENT_RTYPE : int
{
};

// The answer to a ship that asks to dock (pub::SpaceObj::Dock); 0: the
// target is hostile.
enum DOCK_HOST_RESPONSE : int
{
	ACCESS_DENIED = 1,
	DOCK_DENIED = 2,
	DOCK_IN_USE = 3,
	PROCEED_DOCK = 4,
	DOCK = 5,
};

// How the client shows a mission message (pub::Player::DisplayMissionMessage,
// the client's mission status display). 0 / 1: the mission failed /
// succeeded (the text, or "Mission Failed" / "Mission Completed" when it is
// 1); 2 / 3: the same with the text after the heading; 7 - 9: the values of
// the story scripts' Act_NNIds; 10: a mission starts.
enum MissionMessageType : int
{
	MISSION_MESSAGE_FAILED = 0,
	MISSION_MESSAGE_SUCCEEDED = 1,
	MISSION_MESSAGE_FAILURE = 2,
	MISSION_MESSAGE_SUCCESS = 3,
	MISSION_MESSAGE_OBJECTIVE = 7,
	MISSION_MESSAGE_HISTORY = 8,
	MISSION_MESSAGE_OBJECTIVE_HISTORY = 9,
	MISSION_MESSAGE_START = 10,
};

// The connections pub::System::EnumerateConnections lists.
enum ConnectionType : int
{
	CONNECTION_ANY = 0,
	CONNECTION_JUMP_GATE = 1,
	CONNECTION_JUMP_HOLE = 2,
};

enum ZoneShape : int;
enum FORMATION_RTYPE : int;

enum MVEmptyReason : int
{
};

namespace pub
{
	// What EnumerateCargo calls for every item of cargo.
	struct CargoEnumerator
	{
		virtual void cargo(const unsigned int& good, int count, unsigned short id) = 0;
	};

	namespace AI
	{
		SERVER_DEC OP_RTYPE SubmitState(unsigned int ship, BaseOp* op);
		SERVER_DEC OP_RTYPE SubmitDirective(unsigned int ship, BaseOp* op);
		SERVER_DEC OP_RTYPE set_directive_priority(unsigned int ship, DirectivePriority priority);
		SERVER_DEC FORMATION_RTYPE update_formation_state(unsigned int ship, unsigned int leader, const Vector& offset);
		SERVER_DEC int get_behavior_id(unsigned int ship);
		SERVER_DEC int get_state_graph_id(unsigned int ship);
		SERVER_DEC void refresh_state_graph(unsigned int ship);
		SERVER_DEC bool get_personality(unsigned int ship, Personality& personality);
		SERVER_DEC ScanResponse get_scan_response(unsigned int scanner, unsigned int ship, unsigned int unknown);
		SERVER_DEC bool enable_maneuver(unsigned int ship, int maneuver, bool enable);
		SERVER_DEC bool enable_all_maneuvers(unsigned int ship);
		SERVER_DEC bool lock_maneuvers(unsigned int ship, bool lock);
		SERVER_DEC int submit_forced_target(unsigned int ship, unsigned int target);
		SERVER_DEC int remove_forced_target(unsigned int ship, unsigned int target);
		SERVER_DEC bool set_player_enemy_clamp(unsigned int ship, int min, int max);
	}

	namespace Audio
	{
		// The music of a client: the three moods and one to play instead.
		// A new one has no music and no fade time (-1).
		struct Tryptich
		{
			Tryptich() : spaceMusic(0), dangerMusic(0), battleMusic(0), overrideMusic(0), playOnce(false),
				crossFadeDuration(-1.0f)
			{
			}

			unsigned int spaceMusic;
			unsigned int dangerMusic;
			unsigned int battleMusic;
			unsigned int overrideMusic;
			bool playOnce;
			float crossFadeDuration;
		};

		SERVER_DEC int SetMusic(unsigned int client, const Tryptich& music);
		SERVER_DEC int CancelMusic(unsigned int client);
		SERVER_DEC int PlaySoundEffect(unsigned int client, unsigned int sound);
	}

	namespace Controller
	{
		// What Create hands the new controller (the third argument of the
		// content DLL's CreateInstance); the content derives its own
		// parameters from it.
		struct CreateParms
		{
			CreateParms()
			{
			}

			virtual ~CreateParms()
			{
			}
		};

		// The order the controllers get their messages in (the names are
		// those of the startup ini's DLL lines).
		enum PRIORITY : int
		{
			PRIORITY_HIGHEST = 0,
			PRIORITY_ABOVE_NORMAL = 1,
			PRIORITY_NORMAL = 2,
			PRIORITY_BELOW_NORMAL = 3,
			PRIORITY_LOWEST = 4,
		};

		// The argument of the message a timer sends when it runs out (the
		// caller's timer id and data, handed back unchanged).
		struct TimerExpired
		{
			TimerExpired()
			{
			}

			TimerExpired(unsigned int id) : id(id), data(nullptr)
			{
			}

			unsigned int id;
			const void* data;
		};

		// Loads a controller DLL and makes a controller of it; 0 on failure.
		SERVER_DEC unsigned int Create(const char* dll, const char* name, const CreateParms* parms, PRIORITY priority);
		SERVER_DEC void Destroy(unsigned int controller);
		SERVER_DEC int SetHeartbeatInterval(const unsigned int& controller, float interval);
		SERVER_DEC int _SendMessage(const unsigned int& controller, int message, const void* data);
	}

	namespace GF
	{
		SERVER_DEC unsigned int FindBase(const char* nickname);
		SERVER_DEC unsigned int FindLocation(unsigned int base, const char* nickname);
		SERVER_DEC int GetBasePosition(const unsigned int& system, const unsigned int& base, Vector& position);
		SERVER_DEC unsigned int GetSpaceflightLocation();

		SERVER_DEC unsigned int CharacterCreate(const CharacterDescription& description);
		SERVER_DEC void CharacterDestroy(unsigned int* character);
		SERVER_DEC void CharacterSetBehavior(unsigned int character, unsigned long behavior);
		SERVER_DEC unsigned long CharacterBehaviorCreate(const CharacterBehaviorDescription& description);
		SERVER_DEC void CharacterBehaviorDestroy(unsigned long* behavior);
		SERVER_DEC unsigned long AmbientScriptCreate(const AmbientScriptDescription& description);
		SERVER_DEC void AmbientScriptDestroy(unsigned long* script);
		SERVER_DEC unsigned long MissionVendorOfferCreate(const MissionVendorOfferDescription& description);
		SERVER_DEC void MissionVendorOfferDestroy(unsigned long* offer);
		SERVER_DEC int GetMissionVendorOfferCount(unsigned int base, unsigned int client);
		SERVER_DEC void MissionVendorAcceptance(unsigned long mission, bool accepted, const FmtStr& text, unsigned int client);
		SERVER_DEC int ReportWhyMissionVendorEmpty(unsigned int client, MVEmptyReason reason);
		SERVER_DEC unsigned long NewsBroadcastCreate(const NewsBroadcastDescription& description);
		SERVER_DEC void NewsBroadcastDestroy(unsigned long* news);

		SERVER_DEC int GetNumCharacterPlacements(unsigned int location);
		SERVER_DEC int GetCharacterPlacementByName(unsigned int location, const char* name, int& index);
		SERVER_DEC const char* GetCharacterPlacementName(unsigned int location, int index);
		SERVER_DEC unsigned long GetCharacterPlacementOccupancy(unsigned int location, int index);
		SERVER_DEC int GetCharacterPlacementPosture(unsigned int location, int index, unsigned long& posture);
		SERVER_DEC bool GetCharacterPlacementProperties(unsigned int location, int index, SetpointProperties* properties);
		SERVER_DEC bool IsCharacterPlacementNormal(unsigned int location, int index);
		SERVER_DEC bool IsCharacterPlacementSpecial(unsigned int location, int index);
		SERVER_DEC unsigned int GetCharacterOnPlacement(unsigned int location, unsigned int client, int index);
		SERVER_DEC const char* FormCharacterPlacementName(const SetpointProperties* properties);
		SERVER_DEC void EnumerateCharacterPlacementIni(unsigned int location, void (*callback)(int index, INI_Reader* ini, void* context),
			void* context);

		SERVER_DEC int GetBodyPart(const char* name, int kind);
		SERVER_DEC int GetAccessory(const char* name);
		SERVER_DEC void GetCostumeByID(int id, Costume& costume);
		SERVER_DEC int GetCostumeSkeletonGender(const Costume& costume, int& gender);
		SERVER_DEC float GetRtcPerformanceSlider();
	}

	namespace Market
	{
		SERVER_DEC int GetPrice(unsigned int base, unsigned int good, float& price);
		SERVER_DEC int GetNominalPrice(unsigned int good, float& price);
		SERVER_DEC int GetMinInventory(unsigned int base, unsigned int good, int& minimum);
		SERVER_DEC int GetGoodJumpDist(unsigned int good, unsigned int& distance);
		SERVER_DEC int IsGoodInDemand(unsigned int base, unsigned int good, bool& in_demand);
		SERVER_DEC int GetNumCommoditiesForSale(unsigned int base, int* count);
		SERVER_DEC int GetCommoditiesForSale(unsigned int base, unsigned int* const goods, int* count);
		SERVER_DEC int GetNumCommoditiesInDemand(unsigned int base, int* count);
		SERVER_DEC int GetCommoditiesInDemand(unsigned int base, unsigned int* const goods, int* count);
	}

	namespace Phantom
	{
		SERVER_DEC int Create(unsigned int system, const Vector& size, const Vector& position, const Matrix& orientation,
			unsigned int unknown, void*& phantom);
		SERVER_DEC int Create(unsigned int system, float radius, const Vector& position, unsigned int unknown, void*& phantom);
		SERVER_DEC int Destroy(void* phantom);
		SERVER_DEC int Attach(const unsigned int& object, void* phantom);
		SERVER_DEC int Detach(void* phantom);
		SERVER_DEC int SetActive(void* phantom, bool active);
	}

	namespace Player
	{
		// One objective of a mission.
		struct MissionObjective
		{
			MissionObjective() : unknown00(1)
			{
			}

			unsigned int unknown00;				// its state (1 by default)
			FmtStr text;
		};

		SERVER_DEC int GetName(unsigned int client, std::wstring& name);
		SERVER_DEC int GetRep(const unsigned int& client, int& vibe);
		SERVER_DEC int GetShip(const unsigned int& client, unsigned int& ship);
		SERVER_DEC int GetShipID(const unsigned int& client, unsigned int& arch_id);
		SERVER_DEC int GetSystem(const unsigned int& client, unsigned int& system);
		SERVER_DEC int GetBase(const unsigned int& client, unsigned int& base);
		SERVER_DEC int GetLocation(const unsigned int& client, unsigned int& location);
		SERVER_DEC int GetBody(const unsigned int& client, unsigned int& body);
		SERVER_DEC int GetCharacter(const unsigned int& client, unsigned int& character);
		SERVER_DEC int GetGender(const unsigned int& client, int& gender);
		SERVER_DEC int GetRelativeHealth(const unsigned int& client, float& health);
		SERVER_DEC int GetRemainingHoldSize(const unsigned int& client, float& volume);
		SERVER_DEC int GetAssetValue(const unsigned int& client, float& value);
		SERVER_DEC int InspectCash(const unsigned int& client, int& cash);
		SERVER_DEC int AdjustCash(const unsigned int& client, int amount);
		SERVER_DEC int GetRank(const unsigned int& client, int& rank);
		SERVER_DEC int SetRank(unsigned int client, int rank);
		SERVER_DEC int GetMoneyNeededToNextRank(const unsigned int& client, int& money);
		SERVER_DEC int SetMoneyNeededToNextRank(unsigned int client, int money);
		SERVER_DEC int GetNumKills(const unsigned int& client, int& kills);
		SERVER_DEC int SetNumKills(const unsigned int& client, int kills);
		SERVER_DEC int GetNumMissionSuccesses(const unsigned int& client, int& count);
		SERVER_DEC int SetNumMissionSuccesses(const unsigned int& client, int count);
		SERVER_DEC int GetNumMissionFailures(const unsigned int& client, int& count);
		SERVER_DEC int SetNumMissionFailures(const unsigned int& client, int count);
		SERVER_DEC int AddCargo(const unsigned int& client, const unsigned int& good, unsigned int count, float status, bool mission);
		SERVER_DEC int RemoveCargo(const unsigned int& client, unsigned short id, unsigned int count);
		SERVER_DEC int EnumerateCargo(const unsigned int& client, CargoEnumerator& enumerator);
		SERVER_DEC int SetShipAndLoadout(const unsigned int& client, unsigned int ship, const EquipDescVector& equipment);
		SERVER_DEC int SetCostume(const unsigned int& client, int costume);
		SERVER_DEC int SetInitialPos(const unsigned int& client, const Vector& position);
		SERVER_DEC int SetInitialOrnt(const unsigned int& client, const Matrix& orientation);
		SERVER_DEC int SetCamera(unsigned int client, const Transform& transform, float fov, float unknown);
		SERVER_DEC int RevertCamera(unsigned int client);
		SERVER_DEC int SetStoryCue(const unsigned int& client, unsigned int cue);
		SERVER_DEC int SetMonkey(unsigned int client);
		SERVER_DEC int SetRobot(unsigned int client);
		SERVER_DEC int SetTrent(unsigned int client);
		SERVER_DEC int ForceLand(unsigned int client, unsigned int base);
		SERVER_DEC int LoadHint(unsigned int client, const CostumeHint& hint);
		SERVER_DEC int MarkObj(unsigned int client, unsigned int object, int mark);
		SERVER_DEC int SendNNMessage(unsigned int client, unsigned int message);
		SERVER_DEC int PopUpDialog(unsigned int client, const FmtStr& title, const FmtStr& text, unsigned int buttons);
		SERVER_DEC int CfgInterfaceNotification(unsigned int client, unsigned int unknown, bool flag, int value);
		SERVER_DEC int DisplayMissionMessage(const unsigned int& client, const FmtStr& text, MissionMessageType type, bool flag);
		SERVER_DEC int SetMissionObjectives(const unsigned int& client, const unsigned int& unknown, const MissionObjective* objectives,
			unsigned int count, const FmtStr& title, unsigned char flag, const FmtStr& text);
		SERVER_DEC int ReplaceMissionObjective(const unsigned int& client, const unsigned int& unknown, unsigned int index,
			const MissionObjective& objective);
		SERVER_DEC int SetMissionObjectiveState(const unsigned int& client, const unsigned int& unknown, int state, unsigned int index);
		SERVER_DEC int GetMsnID(unsigned int client, unsigned int& mission);
		SERVER_DEC int SetMsnID(unsigned int client, unsigned int mission, unsigned int set_by, bool flag, unsigned int unknown);
		SERVER_DEC int ReturnBestPath(unsigned int client, const BestPath& path);
		SERVER_DEC int ReturnPlayerStats(unsigned int client, const PlayerStats& stats);

		// The group of a client.
		SERVER_DEC int GetGroupMembers(unsigned int client, std::vector<unsigned int>& members);
		SERVER_DEC int GetGroupSize(unsigned int client, unsigned int& size);
		SERVER_DEC int IsGroupMember(unsigned int client, unsigned int other, bool& member);
		SERVER_DEC int RemoveFromGroup(unsigned int client);
		SERVER_DEC int RewardGroup(unsigned int client, int money);
	}

	namespace Reputation
	{
		// What EnumerateGroups calls for every group.
		struct Enumerator
		{
			virtual bool process(unsigned int group) = 0;
		};

		SERVER_DEC int Alloc(int& vibe, const FmtStr& first_name, const FmtStr& second_name);
		SERVER_DEC int Free(const int& vibe);
		SERVER_DEC int GetReputation(int& vibe, const ID_String& nickname);
		SERVER_DEC int GetReputation(int& vibe, const char* nickname);
		SERVER_DEC int GetReputation(const int& vibe, const unsigned int& group, float& feelings);
		SERVER_DEC int GetReputation(const unsigned int& group, const unsigned int& other, float& feelings);
		SERVER_DEC int SetReputation(const int& vibe, const unsigned int& group, float feelings);
		SERVER_DEC int SetReputation(const unsigned int& group, const unsigned int& other, float feelings);
		SERVER_DEC int GetReputationGroup(unsigned int& group, const char* nickname);
		SERVER_DEC int GetAffiliation(const int& vibe, unsigned int& group);
		SERVER_DEC int SetAffiliation(const int& vibe, const unsigned int& group);
		SERVER_DEC int GetAttitude(const int& vibe, const int& other, float& attitude);
		SERVER_DEC int SetAttitude(const int& vibe, const int& other, float attitude);
		SERVER_DEC int GetRank(const int& vibe, float& rank);
		SERVER_DEC int SetRank(const int& vibe, float rank);
		SERVER_DEC int GetName(const int& vibe, FmtStr& first_name, FmtStr& second_name);
		SERVER_DEC int GetGroupName(const unsigned int& group, unsigned int& name);
		SERVER_DEC int GetShortGroupName(const unsigned int& group, unsigned int& name);
		SERVER_DEC int GetGroupFeelingsTowards(const int& vibe, const unsigned int& group, float& feelings);
		SERVER_DEC int EnumerateGroups(Enumerator& enumerator);
	}

	namespace SpaceObj
	{
		// One good of a ship's cargo (ShipInfo); the list owns them (plain
		// new / delete).
		struct CargoDesc
		{
			unsigned int good;
			unsigned int count;
		};

		// What ActivateEquipment is asked to do: 0 cruise, 1 scan the cargo
		// of a target (EQScanInfo), 2 the first equipment of class 0x1000, 3
		// the lights.
		struct EQInfo
		{
			int type;
			bool activate;						// types 2, 3
			int unknown08;						// type 0: 1 engages
		};

		struct EQScanInfo : public EQInfo
		{
			unsigned int target;
			EquipDescVector cargo;				// what the scan finds
		};

		// What CreateLoot makes a loot object of. A new one is empty, at rest,
		// unrotated and tractorable.
		struct LootInfo
		{
			LootInfo() : system(0), archID(0), infocard(0), owner(0), velocity(0.0f, 0.0f, 0.0f), position(0.0f, 0.0f, 0.0f),
				angularVelocity(0.0f, 0.0f, 0.0f), count(0), hitPtsPercentage(0.0f), canAITractor(true), isMissionLoot(false),
				flag(0)
			{
				orientation.set_identity();
			}

			unsigned int system;
			unsigned int archID;				// the equipment
			unsigned int infocard;
			unsigned int owner;
			Vector velocity;
			Vector position;
			Matrix orientation;
			Vector angularVelocity;
			unsigned int count;
			float hitPtsPercentage;
			bool canAITractor;
			bool isMissionLoot;
			unsigned int flag;
		};

		// A dock of an object.
		struct TerminalInfo
		{
			char hardpoint[32];
			int type;
		};

		// Where GetEmptyPos looks (the enumerators are not known).
		enum PosSelectionType : int
		{
		};

		struct ShipInfo;
		struct SolarInfo;

		SERVER_DEC int Create(unsigned int& ship, const ShipInfo& info);
		SERVER_DEC int CreateSolar(unsigned int& solar, const SolarInfo& info);
		SERVER_DEC int CreateLoot(unsigned int& loot, const LootInfo& info);
		SERVER_DEC int Destroy(unsigned int object, DestroyType type);
		SERVER_DEC int ExistsAndAlive(unsigned int object);
		SERVER_DEC int GetSystem(unsigned int object, unsigned int& system);
		SERVER_DEC int GetType(unsigned int object, unsigned int& type);
		SERVER_DEC int GetArchetypeID(const unsigned int& object, unsigned int& arch_id);
		SERVER_DEC int GetGoodID(const unsigned int& object, unsigned int& good);
		SERVER_DEC int GetSolarArchetypeID(unsigned int solar, unsigned int& arch_id);
		SERVER_DEC int GetSolarArchetypeNickname(char* nickname, int size, unsigned int solar);
		SERVER_DEC int GetSolarParent(const unsigned int& solar, unsigned int& parent);
		SERVER_DEC int GetSolarRep(unsigned int solar, int& vibe);
		SERVER_DEC int GetRep(unsigned int object, int& vibe);
		SERVER_DEC int GetVoiceID(const unsigned int& object, unsigned int& voice);
		SERVER_DEC int GetLocation(unsigned int object, Vector& position, Matrix& orientation);
		SERVER_DEC int GetMotion(unsigned int object, Vector& velocity, Vector& angular_velocity);
		SERVER_DEC int GetCenterOfMass(const unsigned int& object, Vector& center);
		SERVER_DEC int GetRadius(const unsigned int& object, float& radius, Vector& center);
		SERVER_DEC int GetBurnRadius(const unsigned int& object, float& radius, Vector& center);
		SERVER_DEC int GetMass(const unsigned int& object, float& mass);
		SERVER_DEC int GetHardpoint(const unsigned int& object, const char* name, Vector* position, Matrix* orientation);
		SERVER_DEC int GetHealth(const unsigned int& object, float& hit_pts, float& max_hit_pts);
		SERVER_DEC int GetRelativeHealth(const unsigned int& object, float& health);
		SERVER_DEC int SetRelativeHealth(const unsigned int& object, float health);
		SERVER_DEC int GetShieldHealth(const unsigned int& object, float& health, float& max_health, bool& online);
		SERVER_DEC int DrainShields(unsigned int object);
		SERVER_DEC int GetInvincible(unsigned int object, bool& player_proof, bool& invincible, float& max_loss);
		SERVER_DEC int SetInvincible(unsigned int object, bool invincible, bool from_players, float min_health);
		SERVER_DEC int SetInvincible2(unsigned int object, bool invincible, bool from_players, float min_health);
		SERVER_DEC int GetTarget(const unsigned int& object, unsigned int& target);
		SERVER_DEC int GetScannerRange(unsigned int object, int& radar, int& cargo_scan);
		SERVER_DEC int GetCargoSpaceOccupied(const unsigned int& object, unsigned int& volume);
		SERVER_DEC int EnumerateCargo(const unsigned int& object, CargoEnumerator& enumerator);
		SERVER_DEC int JettisonEquipment(const unsigned int& object, const unsigned short& id, const int& count);
		SERVER_DEC EQUIPMENT_RTYPE ActivateEquipment(const unsigned int& object, EQInfo* info);
		SERVER_DEC int Activate(const unsigned int& object, bool active, int index);
		SERVER_DEC int AddImpulse(const unsigned int& object, const Vector& impulse, const Vector& point);
		SERVER_DEC int LightFuse(const unsigned int& object, const char* fuse, float delay);
		SERVER_DEC int GetAtmosphereRange(const unsigned int& object, float& range);
		SERVER_DEC int GetDockingTarget(const unsigned int& object, unsigned int& target);
		SERVER_DEC int GetTerminalInfo(const unsigned int& object, int index, TerminalInfo& info);
		SERVER_DEC int GetJumpTarget(const unsigned int& object, unsigned int& system, unsigned int& object_id);
		SERVER_DEC int GetTradelaneNextAndPrev(const unsigned int& ring, unsigned int& next, unsigned int& prev);
		SERVER_DEC int GetEmptyPos(const unsigned int& object, const Transform& transform, const float& radius, const float& range,
			const PosSelectionType& type, Vector& position);
		SERVER_DEC int IsPosEmpty(const unsigned int& system, const Vector& position, const float& radius, bool& empty);
		SERVER_DEC int Dock(const unsigned int& ship, const unsigned int& target, int dock, DOCK_HOST_RESPONSE response);
		SERVER_DEC int DockRequest(const unsigned int& ship, const unsigned int& target);
		SERVER_DEC int InstantDock(const unsigned int& ship, const unsigned int& target, int dock);
		SERVER_DEC int Launch(const unsigned int& ship, const unsigned int& from, int dock);
		SERVER_DEC int JumpIn(const unsigned int& ship, const unsigned int& gate);
		SERVER_DEC int Relocate(const unsigned int& object, const unsigned int& system, const Vector& position, const Matrix& orientation);
		SERVER_DEC int FormationResponse(const unsigned int& ship, FORMATION_RTYPE response);
		SERVER_DEC int LaneResponse(const unsigned int& ship, int response);
		SERVER_DEC int RequestSpaceScript(const unsigned int& object, const Vector& position, const int& kind, unsigned int unknown,
			const char* script);
		SERVER_DEC int SendComm(unsigned int sender, unsigned int receiver, unsigned int voice, const Costume* costume,
			unsigned int name, unsigned int* lines, int line_count, unsigned int type, float delay, bool global);
	}

	namespace System
	{
		// An object of a system file (EnumerateObjects; the strings are cut
		// at 32 characters, without a terminator then).
		struct SysObj
		{
			char nickname[32];
			Vector position;
			unsigned int archID;
			unsigned int idsName;
			unsigned int idsInfo;
			char reputation[32];
			unsigned int dockWith;
			unsigned int gotoSystem;
			unsigned int system;
		};

		// What EnumerateObjects calls for every object; false stops.
		struct SysObjEnumerator
		{
			virtual bool operator()(const SysObj& object) = 0;
		};

		// What EnumerateZones calls for every zone, with the system file's
		// reader at the zone's section.
		struct ZoneEnumerator
		{
			virtual void zone(const unsigned int& id, INI_Reader& ini) = 0;
		};

		// What EnumerateConnections fills in: up to ten connections.
		struct ConnectionEnumerator
		{
			ConnectionEnumerator() : count(0)
			{
			}

			unsigned int system[10];			// the system the connection leads to
			ID_String destination[10];
			unsigned int object[10];			// the jump gate or hole
			Vector position[10];
			unsigned int count;
		};

		SERVER_DEC int Find(const unsigned int& system, const char* nickname, unsigned int& object);
		SERVER_DEC int GetName(unsigned int system, unsigned int& name);
		SERVER_DEC int LoadSystem(const unsigned int& system);
		SERVER_DEC int EnumerateObjects(const unsigned int& system, SysObjEnumerator& enumerator);
		SERVER_DEC int EnumerateZones(const unsigned int& system, ZoneEnumerator& enumerator);
		SERVER_DEC int EnumerateConnections(const unsigned int& system, ConnectionEnumerator& enumerator, ConnectionType type);
		SERVER_DEC int ScanObjects(const unsigned int& system, unsigned int* const objects, unsigned int max_objects,
			const Vector& position, float radius, unsigned int types, unsigned int& count);
		SERVER_DEC int InZones(unsigned int system, const Vector& position, float radius, unsigned int* const zones,
			unsigned int max_zones, unsigned int& count);
		SERVER_DEC int InZones(unsigned int system, const Transform& eye, float fov, float near_plane, float far_plane,
			unsigned int* const zones, unsigned int max_zones, unsigned int& count);
		SERVER_DEC int GetNestedProperties(const unsigned int& system, const Vector& position, unsigned long& properties);
	}

	namespace Zone
	{
		SERVER_DEC unsigned int GetId(unsigned int system, const char* nickname);
		SERVER_DEC bool VerifyId(unsigned int zone);
		SERVER_DEC unsigned int GetSystem(unsigned int zone);
		SERVER_DEC int GetName(unsigned int zone, unsigned int& name);
		SERVER_DEC Vector GetPos(unsigned int zone);
		SERVER_DEC int GetOrientation(const unsigned int& zone, Matrix& orientation);
		SERVER_DEC int GetShape(unsigned int zone, ZoneShape& shape);
		SERVER_DEC int GetSize(unsigned int zone, Vector& size);
		SERVER_DEC float GetRadius(unsigned int zone);
		SERVER_DEC int GetProperties(unsigned int zone, unsigned long& properties);
		SERVER_DEC int GetPopulation(unsigned int zone, const weighted_vector<unsigned int>*& population);
		SERVER_DEC int GetLootableInfo(unsigned int zone, ID_String& loot, ID_String& crate, int& difficulty, int& min_count,
			int& max_count);
		SERVER_DEC bool InZone(unsigned int zone, const Vector& position, float radius);
		SERVER_DEC float GetDistance(unsigned int zone, const Vector& position);
		SERVER_DEC float ClassifyPoint(unsigned int zone, const Vector& position);
		SERVER_DEC bool Intersect(unsigned int zone, const Vector& from, const Vector& to, Vector& intersection);
	}

	// Single player or the server of a multiplayer game.
	SERVER_DEC bool SinglePlayer();

	// The game time and the real time, in seconds.
	SERVER_DEC int GetTime(double& seconds);
	SERVER_DEC int GetRwTime(double& seconds);

	// Sends 'expired' to the controller after 'seconds'.
	SERVER_DEC int SetTimer(const unsigned int& controller, const Controller::TimerExpired& expired, float seconds);

	// Saves the game of a single player (slot 1: the auto save).
	SERVER_DEC int Save(unsigned int client, unsigned int slot);

	SERVER_DEC HINSTANCE__* DLL_LoadLibrary(const char* name);
	SERVER_DEC IFileSystem* GetDataPath();
	SERVER_DEC void DebugPrint(const char* text, int level);

	// Ids of nicknames and back.
	SERVER_DEC unsigned int GetNicknameId(const char* nickname);
	SERVER_DEC unsigned short MakeId(const char* name);
	SERVER_DEC int GetShipID(unsigned int& arch_id, const char* nickname);
	SERVER_DEC int GetEquipmentID(unsigned int& arch_id, const char* nickname);
	SERVER_DEC int GetGoodID(unsigned int& good, const char* nickname);
	SERVER_DEC int GetLoadoutID(unsigned int& loadout, const char* nickname);
	SERVER_DEC int GetLoadoutName(const unsigned int& loadout, char* name, int size);
	SERVER_DEC int GetLoadout(EquipDescVector& equipment, const unsigned int& loadout);
	SERVER_DEC int GetCostumeID(int& costume, const char* nickname);
	SERVER_DEC int GetVoiceID(unsigned int& voice, const char* nickname);
	SERVER_DEC int GetSystemID(unsigned int& system, const char* nickname);
	SERVER_DEC unsigned int GetSystemNickname(char* nickname, unsigned int size, const unsigned int& system);
	SERVER_DEC int GetBaseID(unsigned int& base, const char* nickname);
	SERVER_DEC unsigned int GetBaseNickname(char* nickname, unsigned int size, const unsigned int& base);
	SERVER_DEC int GetBaseStridName(unsigned int& name, const unsigned int& base);
	SERVER_DEC unsigned int GetLocationNickname(char* nickname, unsigned int size, const unsigned int& location);

	// The universe: bases, locations and gates of a system, the systems.
	SERVER_DEC int GetBases(const unsigned int& system, unsigned int* const bases, unsigned int max_bases, unsigned int& count);
	SERVER_DEC int GetLocations(const unsigned int& base, unsigned int* const locations, unsigned int max_locations,
		unsigned int& count);
	SERVER_DEC int GetSystem(unsigned int& system, const unsigned int& base);
	SERVER_DEC int GetSystemGateConnection(const unsigned int& gate, unsigned int& system);
	SERVER_DEC bool NextSystemID(unsigned int& system);
	SERVER_DEC bool NextBaseID(unsigned int& base);
	SERVER_DEC int GetNavMapScale(unsigned int system, float& scale);
	SERVER_DEC int BuildSystemReader(INI_Reader& ini, const unsigned int& system);
	SERVER_DEC int BuildBaseReader(INI_Reader& ini, const unsigned int& base);
	SERVER_DEC int ReportFreeTerminal(unsigned int object, int terminal);

	// Archetypes and goods.
	SERVER_DEC int GetType(const unsigned int& arch_id, unsigned int& type);
	SERVER_DEC int GetSolarType(const unsigned int& arch_id, unsigned int& type);
	SERVER_DEC int GetFullHealth(const unsigned int& arch_id, unsigned int& hit_pts);
	SERVER_DEC int GetMaxHitPoints(const unsigned int& arch_id, int& hit_pts);
	SERVER_DEC int GetShipArchSTRID(const unsigned int& arch_id, unsigned int& name);
	SERVER_DEC int GetCargoHoldSize(const unsigned int& arch_id, unsigned int& volume);
	SERVER_DEC int GetGoodProperties(const unsigned int& good, float& volume, float& price);
	SERVER_DEC int IsCommodity(const unsigned int& good, bool& commodity);
	SERVER_DEC int TranslateArchToGood(const unsigned int& arch_id, unsigned int& good);
	SERVER_DEC int FindHardpoint(const char* name, unsigned int arch_id, Vector& position, Matrix& orientation);

	// The prefixes of the voice message ids that name a good, a ship or a
	// system.
	SERVER_DEC int TranslateGoodToMsgIdPrefix(unsigned int good, TString<64>& prefix);
	SERVER_DEC int TranslateShipToMsgIdPrefix(unsigned int arch_id, TString<64>& prefix);
	SERVER_DEC int TranslateSystemToMsgIdPrefix(unsigned int system, TString<64>& prefix);
}

// The ship pub::SpaceObj::Create makes. A new one is at rest, unrotated, has no
// reputation and full health.
struct pub::SpaceObj::ShipInfo
{
	ShipInfo() : controller(0), system(0), archID(0), position(0.0f, 0.0f, 0.0f), angularVelocity(0.0f, 0.0f, 0.0f),
		velocity(0.0f, 0.0f, 0.0f), groupName(0), loadout(0), vibe(-1), voiceID(0), base(0), hitPts(-1), unknownB4(0),
		flag(0), rank(0)
	{
		orientation.set_identity();
	}

	unsigned int controller;				// the controller that makes it
	unsigned int system;
	unsigned int archID;
	Vector position;
	Vector angularVelocity;
	Vector velocity;
	Matrix orientation;
	unsigned int groupName;
	unsigned int loadout;
	OwnerList<CargoDesc> cargo;				// the cargo pods added to the equipment
	Costume costume;						// the comm appearance
	int vibe;
	unsigned int voiceID;
	unsigned int base;
	int hitPts;								// -1: full
	unsigned int unknownB4;
	unsigned int flag;
	unsigned int rank;
};

// The solar pub::SpaceObj::CreateSolar makes. A new one is unrotated, has no
// reputation and full health.
struct pub::SpaceObj::SolarInfo
{
	SolarInfo() : unknown00(0), archID(0), system(0), position(0.0f, 0.0f, 0.0f), loadout(0), vibe(-1), voiceID(0), base(0),
		unknown80(true), hitPts(-1), unknownC8(0), flag(0)
	{
		nickname[0] = 0;
		orientation.set_identity();
	}

	unsigned int unknown00;
	unsigned int archID;
	unsigned int system;
	Vector position;
	Matrix orientation;
	unsigned int loadout;
	Costume costume;
	int vibe;
	unsigned int voiceID;
	unsigned int base;						// dock_with
	bool unknown80;
	int hitPts;
	char nickname[64];						// unique: the id of the solar is its hash
	unsigned int unknownC8;
	unsigned int flag;
};

// Server.dll exports the list of cargo descriptions (SrvMisc.cpp instantiates
// it).
#ifndef SERVER_PRIVATE
extern template class SERVER_DEC OwnerList<pub::SpaceObj::CargoDesc>;
#endif

#endif // PUB_H
