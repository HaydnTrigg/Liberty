#pragma once

#ifndef COMMON_H
#define COMMON_H

/*
 * Common.h
 *
 * Interface of Common.dll, the game library the client, the server and the
 * network transports share: the free functions and the global data it
 * exports. Every class has a header of its own next to this one
 * (<Common/EquipDesc.h>, <Common/FmtStr.h> ...); the free functions that work
 * on one class (its operators, Csys_*, the Rect conversions, the rich text
 * layout ...) are declared there. Namespaces have their headers as well
 * (<Common/Archetype.h>, <Common/PhySys.h>, <Common/Reputation.h> ...),
 * except for the clock (<Common/Timing.h>) and the error log
 * (<Common/ErrorHandler.h>), which come with this file, and the archetype id
 * functions below, which the network code uses without the archetypes.
 *
 * COMMON_DEC is dllimport; the Common.dll project defines it as dllexport.
 */

#include <EngBase/IEngine.h>	// INSTANCE_INDEX, ARCHETYPE_INDEX

#ifndef COMMON_DEC
#define COMMON_DEC __declspec(dllimport)
#endif

class Vector;
class Matrix;
class Transform;
class Csys;
class Behavior;
class IBehaviorManager;
class CostumeDescriptions;
class GoodInfoList;
class BaseDataList;
class PetalInterfaceDatabase;
class ILoadingScreen;
struct CObject;
struct IObjRW;
struct IFileSystem;
struct ISpatialPartition;
struct HardpointInfo;
struct JointInfo;
struct ID_String;
struct ICamera;
struct IScriptEngine;
struct ThornEntity;
struct ViewRect;
struct _GUID;
struct _FILETIME;

namespace Geometry
{
	struct Sphere;
	struct Frustum;
}

namespace Universe
{
	struct IZone;
}

//-----------------------------------------------------------------------------
// The game and its threads
//-----------------------------------------------------------------------------

// Which game this process runs: single player (client and server in one
// process, connected by RPCLocal.dll) or the server of a multiplayer game.
COMMON_DEC void SetMultiPlayer(bool multi_player);
COMMON_DEC void SetIsMPServer(bool is_server);
COMMON_DEC bool SinglePlayer();
COMMON_DEC bool IsMPServer();

// In single player, client and server run in turns on their own threads:
// each waits for its permission and gives the other one its permission when
// it is done.
COMMON_DEC void WaitForClientRunPermission();
COMMON_DEC void GiveClientRunPermission();
COMMON_DEC void WaitForServerRunPermission();
COMMON_DEC void GiveServerRunPermission();

// WaitForSingleObject that keeps the window messages of the thread flowing.
COMMON_DEC unsigned long SafeWaitForSingleObject(void* handle, unsigned long milliseconds);

// The loading screen the long loads refresh (<Common/ILoadingScreen.h>).
COMMON_DEC void RegisterLoadingScreen(ILoadingScreen* screen);
COMMON_DEC void RefreshLoadingProgress();

//-----------------------------------------------------------------------------
// Ids, strings and text
//-----------------------------------------------------------------------------

// The sub-object ids every object has: none, the root (the object itself) and
// its power plant.
COMMON_DEC extern const unsigned short SUBOBJ_ID_NONE;
COMMON_DEC extern const unsigned short SUBOBJ_ID_ROOT;
COMMON_DEC extern const unsigned short SUBOBJ_ID_POWER;

// Ids from names: the 32 bit hash of a nickname, the 16 bit id of a
// hardpoint or other short name, and the id of a location of a base.
COMMON_DEC unsigned int CreateID(const char* name);
COMMON_DEC unsigned short MakeId(const char* name);
COMMON_DEC unsigned int MakeLocationID(unsigned int base, const char* name);
COMMON_DEC unsigned int DecodeType(const char* name);
COMMON_DEC _GUID* ParseGUID(const char* text, _GUID* guid);

// Whether an id is no id: 0 apart from its two type bits (CreateID's
// nickname ids have the top bit set, CreateID(nullptr) is 0).
inline bool IsNullID(unsigned int id)
{
	return (id & 0x3FFFFFFF) == 0;
}

// The string cache behind CacheString: StringAlloc returns the cached copy of
// a string (made on the first request).
COMMON_DEC char* StringAlloc(const char* text, bool unique);
COMMON_DEC void StringShutdown();

// Fields of ini text: the index-th comma separated field (without the white
// space around it, in a static buffer), a number, and the index-th field as
// a number.
COMMON_DEC const char* StringIndex(const char* text, unsigned int index);
COMMON_DEC double ParseNumber(const char* text);
COMMON_DEC double ValueNum(const char* text, unsigned int index);

COMMON_DEC bool strequal(const char* a, const char* b);
COMMON_DEC char* safe_strcpy(char* target, int size, const char* text);
COMMON_DEC char* safe_strcat(char* target, int size, const char* text);
COMMON_DEC unsigned short* safe_wcscpy(unsigned short* target, int size, const unsigned short* text);

// Set '*target' to a copy of 'text' on the C heap (null for a null 'text')
// and return it. The old '*target' is not freed.
COMMON_DEC const char* malloc_strcpy(char** target, const char* text);
COMMON_DEC void malloc_strfree(char** target);
COMMON_DEC const unsigned short* malloc_wstrcpy(unsigned short** target, const unsigned short* text);
COMMON_DEC void malloc_wstrfree(unsigned short** target);

// UTF-16 text as hexadecimal digits (four per character) and back.
COMMON_DEC void WideToHex(const unsigned short* text, char* hex);
COMMON_DEC void HexToWide(const char* hex, unsigned short* text);

// A file time as UTF-16 text (a static buffer).
COMMON_DEC const unsigned short* filetime_to_wstring(const _FILETIME& time);

COMMON_DEC void DebugPrint(const char* format, ...);

//-----------------------------------------------------------------------------
// Files and paths
//-----------------------------------------------------------------------------

// Paths: the user's data directory (the save games and the accounts), its
// local counterpart, the screen shot directory, a path of the data file
// system, and creating a directory with its parents.
COMMON_DEC bool GetUserDataPath(char* const path);
COMMON_DEC bool GetUserLocalDataPath(char* const path);
COMMON_DEC bool GetScreenShotPath(char* const path);
COMMON_DEC void GetFileSysPath(char* path, const char* file_name, IFileSystem* file_system);
COMMON_DEC const char* GetFullFilename(const char* file_name);
COMMON_DEC void BuildDirectory(const char* path);

COMMON_DEC void DAEngine_create_filesystem(const char* path, IFileSystem** file_system, const char* search_path);
COMMON_DEC void DAEngine_release_filesystem(IFileSystem** file_system);

// The tuning values of constants.ini (the variables below).
COMMON_DEC bool ReadConstants(const char* file_name);

//-----------------------------------------------------------------------------
// Databases
//-----------------------------------------------------------------------------

COMMON_DEC void GoodList_load(const char* file_name);
COMMON_DEC GoodInfoList* GoodList_get();
COMMON_DEC void GoodList_destroy();

// Goods and the equipment archetypes they stand for.
COMMON_DEC unsigned int Arch2Good(unsigned int arch_id);
COMMON_DEC unsigned int Good2Arch(unsigned int good_id);
COMMON_DEC bool arch_is_combinable(unsigned int arch_id);

COMMON_DEC void BaseDataList_load();
COMMON_DEC void BaseDataList_load_market_data(const char* file_name);
COMMON_DEC BaseDataList* BaseDataList_get();
COMMON_DEC void BaseDataList_destroy();

COMMON_DEC void LoadCostumeDescriptions(const char* file_name);
COMMON_DEC void LoadBodypartDescriptions(const char* file_name);
COMMON_DEC const CostumeDescriptions* GetCostumeDescriptions();
COMMON_DEC void FreeCostumeDescriptions();

COMMON_DEC void PetalDB_load(const char* file_name);
COMMON_DEC const PetalInterfaceDatabase* PetalDB_get();
COMMON_DEC void PetalDB_destroy();

COMMON_DEC void CleanUpDatabases();

//-----------------------------------------------------------------------------
// Objects, engine instances and hardpoints
//-----------------------------------------------------------------------------

// The object at the root of an object's hierarchy, and of an engine
// instance's.
COMMON_DEC CObject* GetRoot(const CObject* object);
COMMON_DEC INSTANCE_INDEX GetRoot(INSTANCE_INDEX instance);

COMMON_DEC IBehaviorManager* GetBehaviorManager(IObjRW* object);
COMMON_DEC Behavior* CREATE_BEHAVIOR(int type);

// The engine instances of a compound object.
COMMON_DEC int CompoundInstanceCount(INSTANCE_INDEX instance);
COMMON_DEC void CompoundInstanceList(INSTANCE_INDEX instance, int* count, INSTANCE_INDEX** list);
COMMON_DEC void CompoundInstanceAnalyze(INSTANCE_INDEX instance, void (*callback)(INSTANCE_INDEX, void*), void* context);
COMMON_DEC INSTANCE_INDEX CompoundInstanceFindFirstName(INSTANCE_INDEX instance, const char* name);
COMMON_DEC INSTANCE_INDEX FindChild(INSTANCE_INDEX instance, const char* name);
COMMON_DEC bool IsDescendant(INSTANCE_INDEX ancestor, INSTANCE_INDEX instance);
COMMON_DEC bool JointEnumCallback(ARCHETYPE_INDEX parent, ARCHETYPE_INDEX child, const JointInfo* joint, void* context);

// Hardpoints of an engine instance: found in object space (_OS) or in parent
// space (_PS), converted to world space or to the object's space.
COMMON_DEC bool FindHardpoint(INSTANCE_INDEX instance, const char* name, INSTANCE_INDEX& found);
COMMON_DEC bool FindHardpoint_OS(INSTANCE_INDEX instance, const char* name, INSTANCE_INDEX& found, HardpointInfo& info);
COMMON_DEC bool FindHardpoint_PS(INSTANCE_INDEX instance, const char* name, INSTANCE_INDEX& found, HardpointInfo& info);
COMMON_DEC void HardpointToWorld(INSTANCE_INDEX instance, HardpointInfo& info);
COMMON_DEC void HardpointToObject(INSTANCE_INDEX instance, HardpointInfo& info);
COMMON_DEC bool HardpointPosition(INSTANCE_INDEX instance, const char* name, Vector* position, Matrix* orientation);
COMMON_DEC bool HardpointPositionA(ARCHETYPE_INDEX archetype, const char* name, Vector* position, Matrix* orientation);
COMMON_DEC int NumHardpoints(INSTANCE_INDEX instance, bool recurse);

// Where an explosion pushes a part (an engine instance) off its parent: the
// direction away from the parent, the joint's axis and the point.
COMMON_DEC void ComputeExplosiveImpulses(INSTANCE_INDEX instance, Vector& away, Vector& axis, Vector& point);

// Spatial indexes of objects (<Common/ISpatialPartition.h>).
COMMON_DEC ISpatialPartition* NewSpatial(const char* kind);
COMMON_DEC void FreeSpatial(ISpatialPartition* spatial);

COMMON_DEC bool SphereCull(const Geometry::Sphere& sphere, const Universe::IZone* zone);
COMMON_DEC bool FrustumCull(const Geometry::Frustum& frustum, const Universe::IZone* zone);

// Screen extents of a sphere seen by a camera.
COMMON_DEC long get_projected_bounding_box(ICamera* camera, const Vector& center, float radius, ViewRect* rect, float& depth);
COMMON_DEC long get_projected_bounding_sphere(ICamera* camera, const Vector& center, float radius, float& x, float& y, float& r, float& depth);

COMMON_DEC void ToggleIceCap(bool enable);

//-----------------------------------------------------------------------------
// Thorn scripts
//-----------------------------------------------------------------------------

COMMON_DEC IScriptEngine* ThornScriptLoad(const char* file_name);
COMMON_DEC void ThornScriptDestroy(IScriptEngine** script);
COMMON_DEC Csys ThornScriptGetCsys(IScriptEngine* script, const char* entity);
COMMON_DEC bool ThornGetUserFloat(IScriptEngine* script, int entity, const char* name, float* value);
COMMON_DEC bool ThornGetUserInt(IScriptEngine* script, int entity, const char* name, int* value);
COMMON_DEC const char* ThornGetUserString(IScriptEngine* script, int entity, const char* name);
COMMON_DEC unsigned long ThornGetRenderType(const ThornEntity* entity, const char* name);

//-----------------------------------------------------------------------------
// Math
//-----------------------------------------------------------------------------

COMMON_DEC Matrix EulerMatrix(const Vector& angles);
COMMON_DEC Matrix RotateMatrix(const Vector& angles);
COMMON_DEC Matrix LookMatrix(const Vector& direction);
COMMON_DEC Matrix LookMatrixYup(const Vector& direction);
COMMON_DEC Matrix GetDirectionMatrix(const Transform& transform, const Vector& target);

// Random points.
COMMON_DEC Vector RandomVector(float length);
COMMON_DEC Vector random_on_unit_sphere();
COMMON_DEC Vector random_inside_sphere(float radius);
COMMON_DEC Vector random_inside_box(float x, float y, float z);
COMMON_DEC Vector random_inside_cylinder(float radius, float height);
COMMON_DEC Vector random_inside_ellipsoid(float x, float y, float z);
COMMON_DEC Vector random_inside_ring(float outer_radius, float inner_radius, float height);
COMMON_DEC Vector random_sphere_constrained(const Vector& direction, float angle);
COMMON_DEC Vector random_sphere_constrained_2(const Vector& direction, float min_angle, float max_angle);

// The volume of the intersection of two spheres a distance apart.
COMMON_DEC float GetSphereIntersectVol(float distance, float radius1, float radius2);

//-----------------------------------------------------------------------------
// Tuning values (constants.ini)
//-----------------------------------------------------------------------------

COMMON_DEC extern float JETTISONED_CARGO_VELOCITY;
COMMON_DEC extern float LOOT_OWNER_SAFE_TIME;
COMMON_DEC extern float LOOT_UNSEEN_LIFE_TIME;
COMMON_DEC extern float LOOT_UNSEEN_RADIUS;
COMMON_DEC extern float PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE;
COMMON_DEC extern float PLAYER_COLLISION_GROUP_HIT_PTS_SCALE;
COMMON_DEC extern float COLLISION_DAMAGE_FACTOR;
COMMON_DEC extern int MAX_PLAYER_AMMO;
COMMON_DEC extern float MUZZLE_CONE_ANGLE;
COMMON_DEC extern float FIRE_FAILED_DELAY;
COMMON_DEC extern ID_String FIRE_FAILED_SOUND;
COMMON_DEC extern ID_String SND_CARGO_JETTISONED;
COMMON_DEC extern bool PlayerTrailAvailable;
COMMON_DEC extern double DaysPerSecond;

// Voices: the range of the chatter and of the background talk (walla) and
// the priorities that cut them off.
COMMON_DEC extern float CHATTER_MAX_DIST;
COMMON_DEC extern float CHATTER_MAX_DIST_ATTEN;
COMMON_DEC extern float CHATTER_START_ATTEN;
COMMON_DEC extern int COMM_CONFLICT_PRIORITY_CUTOFF;
COMMON_DEC extern float COMM_PLAYER_FAR_DIST;
COMMON_DEC extern float COMM_PLAYER_FAR_DIST_ATTEN;
COMMON_DEC extern float WALLA_MAX_DIST;
COMMON_DEC extern float WALLA_MAX_DIST_ATTEN;
COMMON_DEC extern int WALLA_PRIORITY_CUTOFF;
COMMON_DEC extern float WALLA_START_ATTEN;
COMMON_DEC extern float MUSIC_CROSS_FADE_DELAY;

// The fuse a ship lights when it dies in a comm, and the location id of open
// space (the player is not in a base).
COMMON_DEC extern ID_String DEATH_COMM_FUSE;
COMMON_DEC extern ID_String SpaceflightLocationID;

// The messages every state machine knows (<Common/StateMachine.h>).
COMMON_DEC extern const unsigned int SMM_CHANGE_STATE;
COMMON_DEC extern const unsigned int SMM_TIMEOUT;

//-----------------------------------------------------------------------------
// Archetype ids
//-----------------------------------------------------------------------------

namespace Archetype
{
	// Archetype ids travel as 16 bit numbers in some packets.
	COMMON_DEC unsigned int SmallIDToLargeID(unsigned short id);
	COMMON_DEC unsigned short LargeIDToSmallID(unsigned int id);

	COMMON_DEC int GetArchMaxHitPts(unsigned int archetype);
}

#include "ErrorHandler.h"
#include "ILoadingScreen.h"
#include "Timing.h"

#endif // COMMON_H
