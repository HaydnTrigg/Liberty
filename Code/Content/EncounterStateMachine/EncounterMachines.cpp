#include <stdlib.h>

#include <Server/Space/SpaceMessages.h>

#include "ContentInternal.h"
#include "PlayerClasses.h"
#include "EncounterStateMachine/EncounterStateMachine.h"

/*
 * EncounterMachines.cpp
 *
 * The records of what an encounter spawned and the three state machines
 * that keep them - one for the solars, one for the ships, one for the loot -
 * and turn the server's controller messages about them into messages to the
 * encounter; and the two ship triggers of the battles.
 */

// ---- Objects ----------------------------------------------------------------

void EncounterObjectList::delete_all()
{
	for (EncounterObject* object : *this)
	{
		delete object;
	}
}

EncounterObject* EncounterObjectList::find(unsigned int object)
{
	if (object == 0)
	{
		return nullptr;
	}
	for (EncounterObject* it : *this)
	{
		if (it->object == object)
		{
			return it;
		}
	}
	return nullptr;
}

EncounterObject* EncounterObjectList::find(TString<48> name)
{
	if (name.len == 0)
	{
		return nullptr;
	}
	for (EncounterObject* it : *this)
	{
		if (name == static_cast<const char*>(it->name))
		{
			return it;
		}
	}
	return nullptr;
}

// ---- Solars -----------------------------------------------------------------

EncounterSolarMachine::~EncounterSolarMachine()
{
	solars.delete_all();
}

bool EncounterSolarMachine::handle_event(const SMEventData* event, const int& state)
{
	if (state != 0)
	{
		return false;
	}

	if (const ObjectDestroyedMessage* data =
		static_cast<const ObjectDestroyedMessage*>(GetControllerData(event, CONTROLLER_MSG_OBJECT_DESTROYED)))
	{
		EncounterObject* solar = find(data->object);
		if (solar != nullptr)
		{
			solar->state = OBJECT_DESTROYED;

			SolarStateMessage destroyed(MSG_SOLAR_DESTROYED, solar->object);
			send_immediate_message(&destroyed, owner);
		}
		return true;
	}
	return false;
}

EncounterObjectList EncounterSolarMachine::find(int kind, int state, unsigned int flags)
{
	EncounterObjectList result;
	for (EncounterObject* solar : solars)
	{
		if ((kind == -1 || static_cast<EncounterSolar*>(solar)->kind == kind) && (state == 0 || solar->state == state) &&
			(flags == 0 || (solar->flags & flags) != 0))
		{
			result.push_back(solar);
		}
	}
	return result;
}

// ---- Loot -------------------------------------------------------------------

EncounterLootMachine::~EncounterLootMachine()
{
	loot.delete_all();
}

void EncounterLootMachine::add(const EncounterLoot& record)
{
	loot.push_back(new EncounterLoot(record));

	LootStateMessage created(MSG_LOOT_CREATED, record.object, 0);
	send_immediate_message(&created, owner);
}

bool EncounterLootMachine::handle_event(const SMEventData* event, const int& state)
{
	if (state != 0)
	{
		return false;
	}

	// A player who carries the loot drops it: it goes out of his cargo hold
	// and back into space next to him.
	if (const StateMachineMessage* message = GetStateMessage(event, get_state(), MSG_DROP_LOOT))
	{
		const LootStateMessage* drop = static_cast<const LootStateMessage*>(message);
		const unsigned int ship = drop->value;
		MPlayer* player = FindPlayerByShip(ship);
		EncounterLoot* item = static_cast<EncounterLoot*>(find(drop->object));

		pub::Player::RemoveCargo(item->client, item->cargo, 1);

		pub::SpaceObj::LootInfo info;
		info.system = player->get_system()->get_id();
		info.archID = Good2Arch(item->good);
		info.owner = player->get_ship_id();

		Vector velocity;
		Vector spin;
		pub::SpaceObj::GetMotion(info.owner, velocity, spin);
		info.position = player->get_ship()->get_position() + Vector(0.0f, 10.0f, 0.0f);
		info.velocity = velocity + Vector(0.0f, 10.0f, 0.0f);
		info.angularVelocity = spin;
		info.count = 1;
		info.hitPtsPercentage = static_cast<float>(rand() * (1.0f / 32768.0f) * 0.5) + 0.5f;
		info.canAITractor = false;
		info.isMissionLoot = true;
		pub::SpaceObj::CreateLoot(item->object, info);

		item->state = OBJECT_ALIVE;
		item->count = info.count;
		item->client = 0;
		item->cargo = SUBOBJ_ID_NONE;

		LootStateMessage dropped(MSG_LOOT_DROPPED, item->object, ship);
		send_immediate_message(&dropped, owner);
		return true;
	}

	if (const ObjectDestroyedMessage* data =
		static_cast<const ObjectDestroyedMessage*>(GetControllerData(event, CONTROLLER_MSG_OBJECT_DESTROYED)))
	{
		EncounterLoot* item = static_cast<EncounterLoot*>(find(data->object));
		if (item != nullptr)
		{
			// As shipped: another kind of destruction counts as carried.
			item->state = data->type == FUSE || data->type == VANISH ? OBJECT_DESTROYED : OBJECT_CARRIED;

			if (data->type == FUSE)
			{
				LootStateMessage destroyed(MSG_LOOT_DESTROYED, item->object, 0);
				send_immediate_message(&destroyed, owner);
			}
			else if (data->type == VANISH)
			{
				LootStateMessage vanished(MSG_LOOT_VANISHED, item->object, 0);
				send_immediate_message(&vanished, owner);
			}

			if (item->kind == PART_CRITICAL_LOOT && find(0, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0).empty())
			{
				LootStateMessage gone(MSG_LOOT_ALL_GONE, item->object, data->killer);
				send_immediate_message(&gone, owner);
			}
		}
		return true;
	}

	if (const TractoredMessage* data =
		static_cast<const TractoredMessage*>(GetControllerData(event, CONTROLLER_MSG_TRACTORED)))
	{
		EncounterLoot* item = static_cast<EncounterLoot*>(find(data->loot));
		if (item != nullptr)
		{
			item->count -= data->count;
			item->good = data->good;
			item->cargo = data->id;
			item->client = FindPlayerByShip(data->ship)->get_client();
			if (item->count == 0)
			{
				LootStateMessage tractored(MSG_LOOT_TRACTORED, item->object, data->ship);
				send_immediate_message(&tractored, owner);

				if (item->kind == PART_CRITICAL_LOOT && find(0, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0).empty())
				{
					LootStateMessage gone(MSG_LOOT_ALL_GONE, item->object, data->ship);
					send_immediate_message(&gone, owner);
				}
			}
		}
		return true;
	}

	if (const DockedMessage* data = static_cast<const DockedMessage*>(GetControllerData(event, CONTROLLER_MSG_DOCKED)))
	{
		// The loot a player carries docks with him.
		MPlayer* player = FindPlayerByShip(data->ship);
		if (player != nullptr)
		{
			const EncounterObjectList carried = find(0, PART_CRITICAL_LOOT, 0, OBJECT_CARRIED, player->client);
			for (EncounterObject* item : carried)
			{
				LootPlayerMessage docked(MSG_LOOT_DOCKED, item->object, data->ship, data->target);
				send_immediate_message(&docked, owner);
			}
		}
		return true;
	}

	if (const unsigned int* system_data =
		static_cast<const unsigned int*>(GetControllerData(event, CONTROLLER_MSG_SYSTEM_UNLOADED)))
	{
		// The critical loot left in space goes with its system.
		const unsigned int unloaded = *system_data;
		const EncounterObjectList left = find(0, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0);
		if (!left.empty())
		{
			const unsigned int object = left.front()->object;
			unsigned int system;
			pub::SpaceObj::GetSystem(object, system);
			if (system == unloaded)
			{
				pub::SpaceObj::Destroy(object, VANISH);
			}
		}
		return true;
	}

	return false;
}

EncounterObjectList EncounterLootMachine::find(int goal, int kind, unsigned int owner, int state, unsigned int client)
{
	EncounterObjectList result;
	for (EncounterObject* object : loot)
	{
		const EncounterLoot* item = static_cast<const EncounterLoot*>(object);
		if ((owner == 0 || item->owner == owner) && (client == 0 || item->client == client) &&
			(goal == 0 || item->goal == goal) && (kind == 0 || item->kind == kind) &&
			(state == 0 || item->state == state))
		{
			result.push_back(object);
		}
	}
	return result;
}

// ---- Ships ------------------------------------------------------------------

EncounterShipMachine::~EncounterShipMachine()
{
	ships.delete_all();
}

bool EncounterShipMachine::handle_event(const SMEventData* event, const int& state)
{
	if (state != 0)
	{
		return false;
	}

	if (const ObjectDestroyedMessage* data =
		static_cast<const ObjectDestroyedMessage*>(GetControllerData(event, CONTROLLER_MSG_OBJECT_DESTROYED)))
	{
		EncounterShip* ship = static_cast<EncounterShip*>(find(data->object));
		if (ship != nullptr)
		{
			ship->state = OBJECT_DESTROYED;

			ShipStateMessage destroyed(MSG_SHIP_DESTROYED, ship->group, ship->object);
			send_immediate_message(&destroyed, owner);

			// The last ship of the group, the last target of the group.
			const EncounterObjectList group = find_group(ship->group);
			unsigned int count = 0;
			bool targets_left = false;
			for (EncounterObject* other : group)
			{
				if (other->state == OBJECT_DESTROYED)
				{
					count++;
				}
				if (other->state == OBJECT_ALIVE && (other->flags & OBJECT_TARGET) != 0)
				{
					targets_left = true;
				}
			}
			if (count == group.size())
			{
				ShipStateMessage group_destroyed(MSG_SHIP_GROUP_DESTROYED, ship->group, ship->object);
				send_immediate_message(&group_destroyed, owner);
			}
			if ((ship->flags & OBJECT_TARGET) != 0 && !targets_left)
			{
				ShipStateMessage last(MSG_SHIP_LAST_DESTROYED, ship->group, ship->object);
				send_immediate_message(&last, owner);
			}
		}
		return true;
	}
	return false;
}

EncounterObjectList EncounterShipMachine::find(int role, int state, unsigned int flags)
{
	EncounterObjectList result;
	for (EncounterObject* ship : ships)
	{
		if ((role == 0 || static_cast<EncounterShip*>(ship)->role == role) && (state == 0 || ship->state == state) &&
			(flags == 0 || (ship->flags & flags) != 0))
		{
			result.push_back(ship);
		}
	}
	return result;
}

EncounterObjectList EncounterShipMachine::find_group(int group)
{
	EncounterObjectList result;
	if (group != -1)
	{
		for (EncounterObject* ship : ships)
		{
			if (static_cast<EncounterShip*>(ship)->group == group)
			{
				result.push_back(ship);
			}
		}
	}
	return result;
}

// ---- Triggers ---------------------------------------------------------------

// Tested on entering the waiting state and whenever an object is destroyed.
bool ShipCountTrigger::on_wait(const SMEventData* event, const int& state)
{
	if (state != 1)
	{
		return false;
	}

	if (IsEnterEvent(event) || GetControllerData(event, CONTROLLER_MSG_OBJECT_DESTROYED) != nullptr)
	{
		if (count_ships() <= count)
		{
			set_state(2);
		}
		return true;
	}
	return false;
}

int ShipCountTrigger::count_ships()
{
	int alive = 0;
	for (EncounterObject* ship : *ships)
	{
		if (ship->hostile && ship->state == OBJECT_ALIVE)
		{
			alive++;
		}
	}
	return alive;
}

// Tested on entering the waiting state (the lowest health) and when a ship of
// the role is hit: it fires when the hit took it down by 'percent' points or
// more.
bool ShipHealthTrigger::on_wait(const SMEventData* event, const int& state)
{
	if (state != 1)
	{
		return false;
	}

	if (IsEnterEvent(event))
	{
		const int health = lowest_health();
		if (health != -1 && health <= percent)
		{
			set_state(2);
		}
		return true;
	}

	if (const DamageMessage* hit = static_cast<const DamageMessage*>(GetControllerData(event, CONTROLLER_MSG_DAMAGE)))
	{
		for (EncounterObject* ship : *ships)
		{
			if (ship->object == hit->object)
			{
				if (static_cast<EncounterShip*>(ship)->role == role)
				{
					float health;
					float max_health;
					pub::SpaceObj::GetHealth(ship->object, health, max_health);
					if (static_cast<int>(hit->relativeDamage * -100.0f) - static_cast<int>(health / max_health * -100.0f) <
						percent)
					{
						set_object(ship->object);
						set_state(2);
					}
				}
				break;
			}
		}
		return true;
	}

	return false;
}

int ShipHealthTrigger::lowest_health()
{
	int lowest = -1;
	for (EncounterObject* ship : *ships)
	{
		if (ship->hostile && ship->state == OBJECT_ALIVE && static_cast<EncounterShip*>(ship)->role == role)
		{
			float health;
			float max_health;
			pub::SpaceObj::GetHealth(ship->object, health, max_health);

			const int percent = static_cast<int>(health / max_health * 100.0f);
			if (lowest == -1 || percent < lowest)
			{
				lowest = percent;
			}
		}
	}
	return lowest;
}
