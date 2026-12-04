#include <list>

#include <Common/CCounterMeasure.h>
#include <Common/CEGun.h>
#include <Common/CEquipTraverser.h>
#include <Common/CGuided.h>
#include <Common/CLoot.h>
#include <Common/CMine.h>
#include <Common/CShip.h>
#include <Common/CSolar.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/GameObject.h"
#include "Space/Observer.h"
#include "Space/SpaceDefs.h"

/*
 * Observer.cpp
 *
 * What a player's client is told about the objects of its star system.
 */

namespace
{
	// The client's link is this saturated: no more packets this frame.
	const double LINK_SATURATED = 0.9;

	// How near an object must be to be created on the client: 2500 m, a
	// player's ship 5000 m, a ship of the player's group 10000 m.
	const float RANGE_SQ = 6250000.0f;
	const float PLAYER_RANGE_SQ = 25000000.0f;
	const float GROUP_RANGE_SQ = 100000000.0f;

	// Tells a client the target of an object (a gun's, or SUBOBJ_ID_NONE: the
	// object's own).
	void SendTarget(unsigned int client, unsigned int object, unsigned short slot, CSimple* target, unsigned short sub_obj)
	{
		XSetTarget set;
		set.ship = object;
		set.slot = slot;
		set.target = target->get_id();
		set.subObjID = sub_obj;
		pClient->Send_FLPACKET_COMMON_SETTARGET(client, set);
	}

	void SendTarget(unsigned int client, unsigned int object, IObjRW* target, unsigned short sub_obj)
	{
		XSetTarget set;
		set.ship = object;
		set.slot = SUBOBJ_ID_NONE;
		set.target = target->get_id();
		set.subObjID = sub_obj;
		pClient->Send_FLPACKET_COMMON_SETTARGET(client, set);
	}
}

Observer::Observer(unsigned int client) : leaving(false), time(0.0), client(client), position(0.0f, 0.0f, 0.0f)
{
}

void Observer::update(double delta)
{
	if (SinglePlayer())
	{
		return;
	}

	time += delta;

	GameObject* ship = FindGameObject(Players[client].ship);
	if (ship != nullptr)
	{
		position = ship->get_position();
	}

	// The objects the client has (their simulation runs on), and the others.
	std::list<RemoteObject*> known;
	std::list<RemoteObject*> unknown;
	for (const auto& remote : remotes)
	{
		if (remote->created)
		{
			known.push_back(remote.get());
			remote->sim.Doit(delta);
		}
		else
		{
			unknown.push_back(remote.get());
		}
	}

	const auto saturated = [this]() { return pClient->CDPClientProxy__GetLinkSaturation(client) >= LINK_SATURATED; };
	if (saturated())
	{
		return;
	}

	// The objects that came into range are created on the client.
	for (RemoteObject* remote : unknown)
	{
		GameObject* object = remote->object;
		if (!in_range(object))
		{
			continue;
		}
		if (saturated())
		{
			return;
		}

		if (CLoot* loot = CObjectCast<CLoot>(object))
		{
			FLPACKET_CREATELOOT_ITEM item;
			FillLootInfo(item, loot);
			item.flagged = object->has_flag(client);

			FLPACKET_CREATELOOT info;
			info.ownerID = loot->owner;
			info.unknown04 = 5;
			info.items = &item;
			info.count = 1;
			info.flagged = object->has_flag(client);
			info.temporary = loot->is_loot_temporary();
			pClient->Send_FLPACKET_SERVER_CREATELOOT(client, info);
		}
		else if (CShip* cship = CObjectCast<CShip>(object))
		{
			CShipCreateInfo info;
			FillShipInfo(info, cship);
			info.playerVibe = Players[client].get_reputation();
			info.flagged = object->has_flag(client);
			pClient->Send_FLPACKET_SERVER_CREATESHIP(client, info);

			// Its target and its guns' targets.
			IObjRW* target = cship->get_target();
			if (target != nullptr)
			{
				SendTarget(client, cship->get_id(), target, cship->get_sub_target());
			}

			CEquipTraverser traverser(EQUIP_GUN);
			for (CEGun* gun = CEGun::cast(cship->equipManager.Traverse(traverser)); gun != nullptr;
				gun = CEGun::cast(cship->equipManager.Traverse(traverser)))
			{
				CSimple* gunTarget = nullptr;
				unsigned short gunSubTarget = SUBOBJ_ID_NONE;
				gun->GetTarget(gunTarget, gunSubTarget);
				if (gunTarget != nullptr)
				{
					SendTarget(client, info.id, gun->GetID(), gunTarget, gunSubTarget);
				}
			}
		}
		else if (CCounterMeasure* counterMeasure = CObjectCast<CCounterMeasure>(object))
		{
			FLPACKET_CREATECOUNTER info;
			FillProjectileInfo(info, counterMeasure);
			pClient->Send_FLPACKET_SERVER_CREATECOUNTER(client, info);
		}
		else if (CMine* mine = CObjectCast<CMine>(object))
		{
			FLPACKET_CREATEMINE info;
			FillProjectileInfo(info, mine);
			pClient->Send_FLPACKET_SERVER_CREATEMINE(client, info);
		}
		else if (CGuided* guided = CObjectCast<CGuided>(object))
		{
			FLPACKET_CREATEGUIDED info;
			FillGuidedInfo(info, guided);
			pClient->Send_FLPACKET_SERVER_CREATEGUIDED(client, info);

			IObjRW* target = guided->get_target();
			if (target != nullptr)
			{
				SendTarget(client, guided->get_id(), target, guided->get_sub_target());
			}
		}

		remote->created = true;
		known.push_back(remote);
		remote->sim.Reset();
	}

	// Those that went out of range are destroyed on the client; those whose
	// simulation on the client drifted (AI objects: the players' own clients
	// report theirs) want a position update, the oldest first.
	std::list<RemoteObject*> sync;
	for (RemoteObject* remote : known)
	{
		if (saturated())
		{
			return;
		}

		GameObject* object = remote->object;
		if (!in_range(object))
		{
			FLPACKET_DESTROYOBJECT info;
			info.unknown00 = object->get_id();
			info.unknown04 = VANISH;
			pClient->Send_FLPACKET_SERVER_DESTROYOBJECT(client, info);
			remote->created = false;
			continue;
		}

		if (object->csimple()->GetOwnerPlayer() != 0)
		{
			continue;
		}

		const Quaternion orientation(object->get_orientation());
		if (remote->sim.CheckForSync(position, object->get_position(), orientation))
		{
			const double simulationTime = remote->sim.GetSimulationTime();
			auto it = sync.begin();
			while (it != sync.end() && simulationTime < (*it)->sim.GetSimulationTime())
			{
				++it;
			}
			sync.insert(it, remote);
		}
	}

	for (RemoteObject* remote : sync)
	{
		if (saturated())
		{
			return;
		}

		GameObject* object = remote->object;
		const Vector& objectPosition = object->get_position();
		const Quaternion orientation(object->get_orientation());

		SSPObjUpdateInfoSimple info;
		info.objID = object->get_id();
		info.dir = orientation;
		info.pos = objectPosition;
		info.timestamp = static_cast<float>(time);
		info.state = -1;

		CShip* cship = CObjectCast<CShip>(object);
		if (cship != nullptr)
		{
			info.throttle = cship->throttle;
			info.state = static_cast<char>(object->get_behavior_id());
		}
		else
		{
			info.throttle = 0.0f;
		}

		pClient->Send_FLPACKET_COMMON_UPDATEOBJECT(client, info);
		remote->sim.RemoteUpdate(objectPosition, orientation, time);
	}

	if (saturated())
	{
		return;
	}

	// The state of the objects damaged while the client did not have them,
	// once they are in range.
	std::list<GameObject*> objects;
	for (unsigned int id : damaged)
	{
		GameObject* object = FindGameObject(id);
		if (object != nullptr && in_range(object))
		{
			objects.push_back(object);
		}
	}

	for (GameObject* object : objects)
	{
		if (saturated())
		{
			return;
		}

		DamageList damage;
		damage.set_cause(DC_STATE);
		object->limit_damage(damage, 2.0f);
		if (!damage.damageEntries.empty())
		{
			pClient->Send_FLPACKET_SERVER_DAMAGEOBJECT(client, object->get_id(), damage);
		}
		damaged.erase(object->get_id());
	}
}

void Observer::update_object(SSPObjUpdateInfoSimple& info)
{
	if (SinglePlayer())
	{
		return;
	}

	for (const auto& remote : remotes)
	{
		if (remote->object->get_id() == info.objID)
		{
			if (remote->created)
			{
				pClient->Send_FLPACKET_COMMON_UPDATEOBJECT(client, info);
			}
			remote->sim.RemoteUpdate(info.pos, info.dir, info.timestamp);
			return;
		}
	}
}

void Observer::create_ship(CShipCreateInfo& info, GameObject* object)
{
	// Not the player's own ship, and none after the player's ship left.
	if (object->csimple()->GetOwnerPlayer() == client || leaving)
	{
		return;
	}

	if (object->is_dead())
	{
		SERVER_WARNING("Ship(%d) 'dead' before creation packet sent.", object->get_id());
		return;
	}

	add_object(object);
	if (SinglePlayer())
	{
		info.playerVibe = Players[client].get_reputation();
		pClient->Send_FLPACKET_SERVER_CREATESHIP(client, info);
	}
}

void Observer::create_solar(CSolarCreateInfo& info, GameObject* object)
{
	// A solar near the player, or one that moves.
	if (!leaving && (in_range(object) || info.dynamic))
	{
		pClient->Send_FLPACKET_SERVER_CREATESOLAR(client, info);
	}
}

void Observer::send_equipment(GameObject* object)
{
	for (const auto& remote : remotes)
	{
		if (remote->object != object)
		{
			continue;
		}

		if (remote->created)
		{
			EquipDescVector equipment;
			CShip* ship = CObjectCast<CShip>(const_cast<CObject*>(object->cobject()));
			ship->get_equip_desc_list(equipment);
			pClient->Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(client, ship->get_id(), equipment, 1);
		}
		return;
	}
}

void Observer::destroy_object(GameObject* object, unsigned int type)
{
	FLPACKET_DESTROYOBJECT info;
	info.unknown00 = object->get_id();
	info.unknown04 = type;

	for (auto it = remotes.begin(); it != remotes.end(); ++it)
	{
		if ((*it)->object->get_id() == info.unknown00)
		{
			if ((*it)->created)
			{
				pClient->Send_FLPACKET_SERVER_DESTROYOBJECT(client, info);
			}
			remotes.erase(it);
			return;
		}
	}

	// Not one it had: the player's own, or a solar (but a waypoint).
	if (object->csimple()->GetOwnerPlayer() == client || (object->get_object_type() & OBJ_SOLARS) != 0)
	{
		pClient->Send_FLPACKET_SERVER_DESTROYOBJECT(client, info);
	}
}

void Observer::damage_object(unsigned int id, DamageList& damage, DamageList& state)
{
	GameObject* object = FindGameObject(id);
	if (object == nullptr)
	{
		return;
	}

	// An object the client has (a trade lane ring: always); a solar it does
	// not have gets its destroyed parts, or is updated when it comes into
	// range.
	CSolar* solar = CObjectCast<CSolar>(const_cast<CObject*>(object->cobject()));
	if (knows(object) || (solar != nullptr && solar->is_lane_ring()))
	{
		pClient->Send_FLPACKET_SERVER_DAMAGEOBJECT(client, id, damage);
	}
	else if (!SinglePlayer() && solar != nullptr)
	{
		if (!state.damageEntries.empty())
		{
			pClient->Send_FLPACKET_SERVER_DAMAGEOBJECT(client, id, state);
		}
		else
		{
			damaged.insert(id);
		}
	}
}

void Observer::send_comm(unsigned int sender, unsigned int receiver, unsigned int voice, Costume costume, unsigned int name,
	unsigned int* lines, int line_count, unsigned int type, float radio_silence)
{
	// The client hears it if it has the sender and the receiver.
	if (knows(sender) && knows(receiver))
	{
		pClient->Send_FLPACKET_SERVER_SENDCOMM(client, sender, receiver, voice, costume, name, lines, line_count, type,
			radio_silence, receiver == Players[client].ship);
	}
}

void Observer::create_countermeasure(FLPACKET_CREATECOUNTER& info, GameObject* object)
{
	if (leaving)
	{
		return;
	}

	if (object->is_dead())
	{
		SERVER_WARNING("CounterMeasure(%d) 'dead' before creation packet sent.", object->get_id());
		return;
	}

	RemoteObject* remote = add_object(object);
	if (SinglePlayer() || in_range(object))
	{
		remote->created = true;
		pClient->Send_FLPACKET_SERVER_CREATECOUNTER(client, info);
	}
}

void Observer::create_loot(FLPACKET_CREATELOOT& info, std::vector<GameObject*>& objects)
{
	if (leaving)
	{
		return;
	}

	for (GameObject* object : objects)
	{
		if (object->is_dead())
		{
			SERVER_ERROR("Loot(%d) 'dead' before creation packet sent.", object->get_id());
			return;
		}

		info.flagged = object->has_flag(client);
		add_object(object);
	}

	// A multiplayer client gets it with the next update.
	if (SinglePlayer())
	{
		pClient->Send_FLPACKET_SERVER_CREATELOOT(client, info);
	}
}

void Observer::create_guided(FLPACKET_CREATEGUIDED& info, std::vector<GameObject*>& objects)
{
	if (leaving || objects.empty())
	{
		return;
	}

	RemoteObject* remote = add_object(objects.front());
	if (SinglePlayer() || in_range(objects.front()))
	{
		remote->created = true;
		pClient->Send_FLPACKET_SERVER_CREATEGUIDED(client, info);
	}
}

void Observer::create_mine(FLPACKET_CREATEMINE& info, GameObject* object)
{
	if (leaving)
	{
		return;
	}

	if (object->is_dead())
	{
		SERVER_WARNING("Mine(%d) 'dead' before creation packet sent.", object->get_id());
		return;
	}

	RemoteObject* remote = add_object(object);
	if (SinglePlayer() || in_range(object))
	{
		remote->created = true;
		pClient->Send_FLPACKET_SERVER_CREATEMINE(client, info);
	}
}

void Observer::explode_asteroid_mine(FLPACKET_EXPLODEASTEROIDMINE& explosion)
{
	if (knows(explosion.id))
	{
		pClient->Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(client, explosion);
	}
}

void Observer::switch_out(const unsigned int& object, const unsigned int& gate)
{
	bool created = false;
	for (auto it = remotes.begin(); it != remotes.end(); ++it)
	{
		if ((*it)->object->get_id() == object)
		{
			created = (*it)->created;
			remotes.erase(it);
			break;
		}
	}

	damaged.clear();

	// The player's own ship: no more creation packets after this.
	if (object == Players[client].ship)
	{
		leaving = true;
	}

	if (created || leaving)
	{
		FLPACKET_SYSTEM_SWITCH_OUT info;
		info.unknown00 = object;
		info.unknown04 = gate;
		pClient->Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(client, info);
	}
}

void Observer::land(const unsigned int& ship, const unsigned int& host, const unsigned int& target)
{
	bool created = false;
	for (auto it = remotes.begin(); it != remotes.end(); ++it)
	{
		if ((*it)->object->get_id() == ship)
		{
			created = (*it)->created;
			remotes.erase(it);
			break;
		}
	}

	FLPACKET_LAND info;
	info.unknown00 = ship;
	info.unknown04 = host;
	info.unknown08 = target;

	const bool own = ship == Players[client].ship;
	if (created || own)
	{
		// A multiplayer player's character is saved on landing.
		if (!SinglePlayer() && own)
		{
			Players[client].save();
		}
		pClient->Send_FLPACKET_SERVER_LAND(client, info);
	}
}

void Observer::ship_group_changed(unsigned int ship)
{
	GameObject* object = FindGameObject(ship);
	if (object != nullptr && knows(object))
	{
		CShip* cship = CObjectCast<CShip>(const_cast<CObject*>(object->cobject()));
		if (cship != nullptr)
		{
			pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_6(client, ship, cship->groupID);
		}
	}
}

RemoteObject* Observer::add_object(GameObject* object)
{
	RemoteObject* remote = remotes.emplace_back(std::make_unique<RemoteObject>()).get();
	remote->object = object;
	remote->created = SinglePlayer();

	// The client's simulation starts where the object is now.
	if (!SinglePlayer())
	{
		const Quaternion orientation(object->get_orientation());
		remote->sim.RemoteUpdate(object->get_position(), orientation, time);
	}
	return remote;
}

bool Observer::in_range(GameObject* object)
{
	if (object == nullptr || SinglePlayer())
	{
		return true;
	}

	const unsigned int owner = object->csimple()->GetOwnerPlayer();
	if (owner == client)
	{
		return true;
	}

	const float distanceSq = (object->get_position() - position).magnitude_squared();
	if (owner != 0)
	{
		CPlayerGroup* group = Players[client].group;
		if (group != nullptr && group == Players[owner].group && distanceSq <= GROUP_RANGE_SQ)
		{
			return true;
		}
		return distanceSq <= PLAYER_RANGE_SQ;
	}
	return distanceSq <= RANGE_SQ;
}

bool Observer::knows(unsigned int id)
{
	if (SinglePlayer())
	{
		return true;
	}
	return knows(FindGameObject(id));
}

bool Observer::knows(GameObject* object)
{
	if (object == nullptr || SinglePlayer())
	{
		return true;
	}

	if (object->csimple()->GetOwnerPlayer() == client)
	{
		return true;
	}

	for (const auto& remote : remotes)
	{
		if (remote->object == object)
		{
			return remote->created;
		}
	}
	return in_range(object);
}

void Observer::get_known_players(std::set<unsigned int>& players)
{
	for (const auto& remote : remotes)
	{
		if (remote->object == nullptr)
		{
			continue;
		}

		const unsigned int owner = remote->object->csimple()->GetOwnerPlayer();
		if (owner != 0 && remote->created)
		{
			players.insert(owner);
		}
	}
}
