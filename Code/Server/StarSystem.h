#pragma once

#ifndef STARSYSTEM_H
#define STARSYSTEM_H

#include <list>
#include <set>
#include <vector>

#include <x86math/3dMath.h>

#include <Common/BaseWatcher.h>
#include <Common/ID_String.h>
#include <Common/IObjDB.h>
#include <Common/SubObjectID.h>

#include "FLNetTypes.h"
#include "ObjectList.h"
#include "Server.h"
#include "pub.h"

/*
 * StarSystem.h
 *
 * The server side of one star system: its objects by kind, the players in
 * it (an Observer each: what the player's client knows), the solars by
 * position, and the objects waiting to launch or land. It is the object
 * database the Common.dll objects of the system connect to (IObjDB).
 * SysDB::SysMap holds one per system. Only count_players is exported.
 */

class INI_Reader;
class Observer;
struct CObject;
struct EqObj;
struct GameObject;
struct ISpatialPartition;
struct Ship;
struct Solar;
struct ExplosionDamageEvent;
struct LootLaunch;
struct MineLaunch;
struct CounterMeasureLaunch;
struct MunitionLaunch;
struct ProjectileLaunch;

namespace PhySys
{
	struct CreateParms;
}

namespace Universe
{
	struct ISystem;
}

// What a solar is made with: the create structure the observers get, and
// three more values.
struct NewSolarInfo
{
	NewSolarInfo() : unknownB4(true), flag(0)
	{
	}

	CSolarCreateInfo info;
	bool unknownB4;
	ID_String nickname;
	unsigned int flag;						// the client the solar is flagged for (0: none)
};

// What a ship is made with: the create structure the observers get, the id
// maker its equipment was numbered with, what IObjInspect::get_data hands
// out (nothing sets it) and the client the ship is flagged for (0: none).
struct NewShipInfo
{
	NewShipInfo() : data(nullptr), flag(0)
	{
	}

	CShipCreateInfo info;
	SubObjectID::EquipIdMaker equipIdMaker;
	const void* data;
	unsigned int flag;
};

class StarSystem : public IObjDB
{
public:
	// An object that reached a dock: the object, what it docked with (null:
	// a base), the dock target. update lands it, or reports the mooring.
	struct Pending
	{
		Watcher<GameObject> object;
		Watcher<GameObject> host;
		unsigned int target;
		bool lands;							// it lands (true) or moors
	};

	struct Unknown24
	{
		unsigned int unknown00;
		unsigned int unknown04;
		unsigned int unknown08;
	};

	StarSystem();

	// IObjDB
	virtual IObjRW* traverse(Iterator& it);
	virtual IObjRW* find_object(const unsigned int& id);

	virtual const Universe::ISystem* get_system() const
	{
		return system;
	}

	virtual ISpatialPartition* get_spatial(unsigned int)
	{
		return spatial;
	}

	// The players in the system but 'client'.
	SERVER_DEC unsigned int count_players(unsigned int client) const;

	unsigned int get_id() const;
	void set_system(unsigned int id);

	// The system's objects: loaded with the first player in, unloaded
	// (single player) with the last one out.
	void startup();
	void shutdown();
	void create_solars();
	void free_all();
	void free_solars();
	void free_asteroids();
	Solar* read_solar(INI_Reader& ini);
	void update(float delta);

	// Players coming and going.
	void enter(unsigned int client);
	void remove_observer(unsigned int client);
	void leave(unsigned int client, unsigned int to_system);
	void remove_client(unsigned int client);
	void get_known_players(unsigned int client, std::set<unsigned int>& players);

	// Objects.
	GameObject* find(unsigned int id);
	GameObject* find(unsigned int id, unsigned int types);
	GameObject* find_solar(const unsigned int& nickname);
	unsigned int find_objects(unsigned int* ids, unsigned int max_ids, const Vector& position, float radius, unsigned int types);
	void find_docking(std::list<IObjRW*>& objects, unsigned int base);
	Ship* create_ship(const NewShipInfo& info);
	Solar* create_solar(NewSolarInfo& info);
	bool remove_solar(GameObject* solar);
	void create_loot(unsigned int owner, unsigned int kind, const LootLaunch* loot, unsigned int count);
	GameObject* create_asteroid(const unsigned int& id);
	GameObject* create_asteroid_mine(const unsigned int& id);
	void spawn_loot(const Vector& position, unsigned int crate, unsigned int contents, unsigned int units);
	void object_destroyed(GameObject* object, DestroyType type);
	void remove_object(unsigned int id);
	void add_active(GameObject* object);
	void remove_active(GameObject* object);
	bool activate(GameObject* object, bool active, unsigned int index);
	void add_ship(GameObject* ship, PhySys::CreateParms* parms, const Vector& position, const Matrix& orientation);
	void remove_ship(GameObject* ship, PhySys::CreateParms* parms);
	void jump_in(GameObject* ship, GameObject* gate, const Vector& position, const Matrix& orientation);
	void jump_out(GameObject* ship, EqObj* gate);
	void launch(GameObject* ship, GameObject* from, int dock);
	void queue_dock(GameObject* object, EqObj* host, unsigned int target, bool lands);

	// Shots, mines, countermeasures, explosions, collisions.
	void launch_mine(const MineLaunch& launch);
	void launch_countermeasure(const CounterMeasureLaunch& launch);
	void launch_munition(const MunitionLaunch& launch);
	void launch_projectiles(const ProjectileLaunch& launch);
	void explosion(const ExplosionDamageEvent& event);
	void explode_asteroid_mine(const FLPACKET_EXPLODEASTEROIDMINE& explosion);
	void damage_applied(GameObject* object, DamageList& damage);
	void object_collision(const SSPObjCollisionInfo& info, GameObject* object);
	void munition_collision(const SSPMunitionCollisionInfo& info);
	void badlands_collision(const SSPBadLandsObjCollisionInfo& info);
	void process_collisions();
	void find_collider(const CObject* object, unsigned int part, GameObject*& found, unsigned short& sub_obj);

	// What the observers are told.
	void update_object(const SSPObjUpdateInfo& info, unsigned int client);
	void guns_fired(const unsigned int& shooter, const std::vector<unsigned short>& guns, const Vector& target, unsigned int client);
	void activate_equip(const unsigned int& ship, const unsigned short& id, bool activate, const int& client);
	void set_gun_target(const unsigned int& ship, const unsigned short& gun, IObjRW* target, const unsigned short& sub_target,
		const int& client);
	void burn_fuse(FLPACKET_BURNFUSE& info);
	void tractor_objects(const int& client, const XTractorObjects& info);
	void tractor_in(GameObject* loot, EqObj* ship, int count, unsigned short tractor);
	void use_item(GameObject* ship, unsigned short id, unsigned int count);
	void go_tradelane(unsigned int ship, unsigned int from, unsigned int to, bool instant, float position);
	void stop_tradelane(unsigned int ship, unsigned int entrance, unsigned int exit);
	void toggle_cruise(const unsigned int& ship, bool activate, bool disrupted, const int& client);
	void toggle_thrusters(const unsigned int& ship, bool activate, const int& client);
	void jettison_cargo(GameObject* ship, unsigned short id, unsigned int count);
	unsigned short add_cargo(GameObject* object, unsigned int arch_id, unsigned int count, float status, bool mission);
	void remove_cargo(GameObject* object, unsigned short id, unsigned int count);
	void send_cargo(GameObject* object);
	void ship_group_changed(unsigned int ship);
	void send_comm(unsigned int sender, unsigned int receiver, unsigned int voice, Costume costume, unsigned int costume_flags,
		unsigned int* lines, int line_count, unsigned int unknown, float delay, bool global);

	const Universe::ISystem* system;
	std::list<Observer> observers;			// one per player in the system
	std::list<Pending> pending;
	ISpatialPartition* spatial;				// the solars by position
	std::vector<Unknown24> unknown24;
	ObjectList ships;
	ObjectList loot;
	ObjectList solars;
	ObjectList guided;
	ObjectList bullets;
	ObjectList mines;
	ObjectList counterMeasures;
	ObjectList asteroids;
	ObjectList active;						// objects with docking ships to watch
	ObjectList dead;						// objects taken out of their list, deleted later
	bool started;							// the objects are loaded
};

#endif // STARSYSTEM_H
