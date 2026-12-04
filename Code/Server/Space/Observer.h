#pragma once

#ifndef OBSERVER_H
#define OBSERVER_H

#include <list>
#include <memory>
#include <set>
#include <vector>

#include <x86math/3dMath.h>

#include <Common/CRemotePhysicsSimulation.h>
#include <Common/Costume.h>
#include <Common/DamageList.h>

#include "FLNetTypes.h"

/*
 * Observer.h
 *
 * What the server keeps per player in a star system: the objects the
 * player's client knows about and what it was last told of them. The star
 * system tells its observers what happens; each decides what its client is
 * told.
 *
 * On a multiplayer server every object the client may see gets a
 * RemoteObject with a CRemotePhysicsSimulation, the server's copy of the
 * client's dead reckoning. Once a frame (update) the objects that came into
 * range are created on the client, those that went out of range destroyed,
 * and those whose simulation drifted get a position update, the oldest
 * first, as long as the client's link is not saturated. Damage dealt to an
 * object the client does not have is remembered and its state sent when the
 * object comes into range. In single player the client has everything.
 */

struct GameObject;

// One object as the client sees it.
struct RemoteObject
{
	RemoteObject() : object(nullptr), created(false)
	{
	}

	GameObject* object;
	CRemotePhysicsSimulation sim;			// the client's dead reckoning of the object
	bool created;							// the client has the object
};

class Observer
{
public:
	explicit Observer(unsigned int client);

	// The star system keeps its observers in a list that copies them in: a
	// copy is a new observer of the same client.
	Observer(const Observer& other) : Observer(other.client)
	{
	}

	Observer& operator=(const Observer&) = delete;

	void update(double delta);
	void update_object(SSPObjUpdateInfoSimple& info);

	// Objects that come into the system or are made, change and go away.
	void create_ship(CShipCreateInfo& info, GameObject* object);
	void create_solar(CSolarCreateInfo& info, GameObject* object);
	void create_countermeasure(FLPACKET_CREATECOUNTER& info, GameObject* object);
	void create_loot(FLPACKET_CREATELOOT& info, std::vector<GameObject*>& objects);
	void create_guided(FLPACKET_CREATEGUIDED& info, std::vector<GameObject*>& objects);
	void create_mine(FLPACKET_CREATEMINE& info, GameObject* object);
	void send_equipment(GameObject* object);
	void destroy_object(GameObject* object, unsigned int type);
	void damage_object(unsigned int id, DamageList& damage, DamageList& state);
	void send_comm(unsigned int sender, unsigned int receiver, unsigned int voice, Costume costume, unsigned int name,
		unsigned int* lines, int line_count, unsigned int type, float radio_silence);
	void explode_asteroid_mine(FLPACKET_EXPLODEASTEROIDMINE& explosion);
	void switch_out(const unsigned int& object, const unsigned int& gate);
	void land(const unsigned int& ship, const unsigned int& host, const unsigned int& target);
	void ship_group_changed(unsigned int ship);

	// An object that is there already: the client gets it on the next
	// update (in single player at once).
	RemoteObject* add_object(GameObject* object);

	// Near enough to be created on the client.
	bool in_range(GameObject* object);

	// The client has the object, or would get it.
	bool knows(unsigned int id);
	bool knows(GameObject* object);

	// The owners of the player ships the client has.
	void get_known_players(std::set<unsigned int>& players);

	std::list<std::unique_ptr<RemoteObject>> remotes;	// every object the client may see
	std::set<unsigned int> damaged;			// objects damaged while the client did not have them
	bool leaving;							// the player's ship left the system: no more creation packets
	double time;							// the time stamp of the position updates
	unsigned int client;
	Vector position;						// where the player's ship is
};

#endif // OBSERVER_H
