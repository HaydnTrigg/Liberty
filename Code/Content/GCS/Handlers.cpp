#include <map>

#include <Common/DamageList.h>
#include <Common/ObjectType.h>
#include <Server/Space/SpaceMessages.h>

#include "MissionBases.h"
#include "GCS/GcsInternal.h"

/*
 * Handlers.cpp
 *
 * The handlers SpaceSupport hands its controller messages to: the phantom
 * handler (a station hails a ship that comes near), the combat handler (the
 * server's damage, death fuse and destruction messages and the content
 * messages of the NPCs' AI become combat events) and the chatter handler
 * (now and then an NPC ship near a player's ship talks). A player's hail
 * goes from the handler list straight to the manager.
 */

namespace
{
	// The radius of the stations' phantoms, and how long a hail keeps the
	// ship from being hailed by the same phantom again (seconds).
	const float PHANTOM_RADIUS = 2500.0f;
	const int HAIL_SECONDS = 30;

	// The distance within which an NPC ship chats to a player's ship, and the
	// chances per heartbeat: that a player is chatted to, then of the topics.
	const float CHATTER_DISTANCE_SQUARED = 2500.0f * 2500.0f;
	const float CHATTER_CHANCE = 1.0f / 120.0f;
	const float CHATTER_RUMOR_CHANCE = 1.0f / 30.0f;
	const float CHATTER_WING_CHANCE = 0.2f;

	// The timer of the phantom handler's pending hails, and the handlers
	// GetGcsHandler made, by kind.
	unsigned int s_hail_timer = NextTimerId();
	std::map<int, GcsHandler*> s_handlers;

	// Kind 1: the combat lines.
	class GcsCombatHandler : public GcsHandler
	{
	public:
		virtual void handle(int message, void* data);

		virtual int get_type()
		{
			return 1;
		}
	};

	// Kind 2: the chatter of NPC ships near a player's ship.
	class GcsChatterHandler : public GcsHandler
	{
	public:
		virtual void handle(int message, void* data);

		virtual int get_type()
		{
			return 2;
		}
	};

	// Whether the ship or one of its group is talking.
	bool IsGroupTalking(NpcShip* npc)
	{
		std::vector<NpcDirectives*> group;
		CollectFollowers(group, npc->get_leader_id());
		for (NpcDirectives* ship : group)
		{
			if (ship->is_in_combat())
			{
				return true;
			}
		}
		return false;
	}

	// Starts the combat lines of an event and records them.
	void HandleCombatEvent(SystemInfo* system, int kind, unsigned int sender, unsigned int receiver)
	{
		AddGcsHistory(kind, system, sender, receiver);

		GcsCombatEvent event(system, kind);
		event.sender = sender;
		event.receiver = receiver;
		GcsManager::instance.handle(&event);
	}
}

// ---- The handlers -------------------------------------------------------

GcsHandler* GetGcsHandler(const int& kind)
{
	std::map<int, GcsHandler*>::iterator it = s_handlers.find(kind);
	if (it != s_handlers.end())
	{
		return it->second;
	}

	GcsHandler* handler;
	switch (kind)
	{
	case 0:
		handler = new GcsPhantomHandler;
		break;

	case 1:
		handler = new GcsCombatHandler;
		break;

	case 2:
		handler = new GcsChatterHandler;
		break;

	default:
		return nullptr;
	}

	s_handlers[kind] = handler;
	return handler;
}

// As shipped: the handlers are deleted, but GetGcsHandler keeps handing them
// out (BUGS.md).
GcsHandlerList::~GcsHandlerList()
{
	for (GcsHandler* handler : handlers)
	{
		delete handler;
	}
}

void GcsHandlerList::add(const int& kind)
{
	handlers.push_back(GetGcsHandler(kind));
}

// A player hails an NPC ship: the manager starts its answer at once.
void GcsHandlerList::receive(int message, void* data)
{
	if (message != CONTROLLER_MSG_HAIL)
	{
		for (GcsHandler* handler : handlers)
		{
			handler->handle(message, data);
		}
		return;
	}

	const HailMessage* hail = static_cast<const HailMessage*>(data);
	GcsPlayerHailEvent event(GetSystemInfo(hail->system));
	event.player = FindPlayerByShip(hail->ship);
	event.npc = event.system->find_npc_ship(hail->target);
	if (event.player != nullptr && event.npc != nullptr)
	{
		GcsManager::instance.handle(&event);
	}
}

// ---- Phantoms -----------------------------------------------------------

GcsPhantomHandler::~GcsPhantomHandler()
{
	remove_phantoms(ALL_OBJECTS);
}

void GcsPhantomHandler::add(const unsigned int& ship, const uintptr_t& phantom, int seconds)
{
	pending.push_back(std::pair<uintptr_t, unsigned int>(phantom, ship));

	pub::Controller::TimerExpired expired(s_hail_timer);
	expired.data = &pending.back();
	pub::SetTimer(g_space_support_id, expired, static_cast<float>(seconds));
}

// A ship of the random population (a group's leader, or a ship that follows
// no one) that enters a station's phantom is hailed, unless it was in the
// last 30 s.
void GcsPhantomHandler::handle(int message, void* data)
{
	switch (message)
	{
	case CONTROLLER_MSG_TIMER_EXPIRED:
		// The oldest pending hail is over (the timers expire in order).
		if (static_cast<const pub::Controller::TimerExpired*>(data)->id == s_hail_timer)
		{
			pending.pop_front();
		}
		break;

	case CONTROLLER_MSG_PHANTOM_ENTER:
		{
			const PhantomMessage* enter = static_cast<const PhantomMessage*>(data);
			std::map<unsigned int, std::map<uintptr_t, unsigned int>>::iterator system = phantoms.find(enter->system);
			if (system == phantoms.end() || is_pending(enter->object, enter->phantom))
			{
				break;
			}

			std::map<uintptr_t, unsigned int>::iterator station = system->second.find(enter->phantom);
			if (station == system->second.end())
			{
				break;
			}

			add(enter->object, enter->phantom, HAIL_SECONDS);

			GcsStationHailEvent event(GetSystemInfo(enter->system));
			NpcShip* npc = event.system->find_npc_ship(enter->object);
			if (npc != nullptr && IsFormationLeader(npc) && npc->is_space_pop())
			{
				event.sender = station->second;
				event.receiver = enter->object;
				GcsManager::instance.handle(&event);
			}
		}
		break;

	case CONTROLLER_MSG_SYSTEM_LOADED:
		create_phantoms(*static_cast<const unsigned int*>(data));
		break;

	case CONTROLLER_MSG_SYSTEM_UNLOADED:
		remove_phantoms(*static_cast<const unsigned int*>(data));
		break;
	}
}

// A phantom around every station and capital ship (no planet) at a base with
// a voice.
void GcsPhantomHandler::create_phantoms(const unsigned int& system)
{
	const unsigned int types = OBJ_STATION | OBJ_CAPITAL;
	unsigned int objects[64];
	unsigned int count;
	pub::System::ScanObjects(system, objects, 64, Vector(0.0f, 0.0f, 0.0f), -1.0f, types, count);

	for (unsigned int i = 0; i < count; i++)
	{
		unsigned int type;
		pub::SpaceObj::GetType(objects[i], type);
		if (!(type & types) || (type & OBJ_PLANET))
		{
			continue;
		}

		unsigned int base;
		pub::SpaceObj::GetDockingTarget(objects[i], base);
		const BaseInfo* info = FindBaseInfo(base);
		if (info == nullptr || !info->HasVoiceInfo())
		{
			continue;
		}

		Vector position;
		Matrix orientation;
		void* phantom;
		pub::SpaceObj::GetLocation(objects[i], position, orientation);
		pub::Phantom::Create(system, PHANTOM_RADIUS, position, OBJ_SHIPS, phantom);
		pub::Phantom::SetActive(phantom, true);
		phantoms[system][reinterpret_cast<uintptr_t>(phantom)] = objects[i];
	}
}

void GcsPhantomHandler::remove_phantoms(const unsigned int& system)
{
	if (system != ALL_OBJECTS)
	{
		// As shipped: the system's entry stays (empty).
		std::map<unsigned int, std::map<uintptr_t, unsigned int>>::iterator it = phantoms.find(system);
		if (it != phantoms.end())
		{
			for (const std::pair<const uintptr_t, unsigned int>& station : it->second)
			{
				pub::Phantom::Destroy(reinterpret_cast<void*>(station.first));
			}
			it->second.clear();
		}
		return;
	}

	for (const std::pair<const unsigned int, std::map<uintptr_t, unsigned int>>& entry : phantoms)
	{
		for (const std::pair<const uintptr_t, unsigned int>& station : entry.second)
		{
			pub::Phantom::Destroy(reinterpret_cast<void*>(station.first));
		}
	}
	phantoms.clear();
}

// ---- Combat -------------------------------------------------------------

void GcsCombatHandler::handle(int message, void* data)
{
	switch (message)
	{
	// A weapon hit a ship.
	case CONTROLLER_MSG_DAMAGE:
		{
			const DamageMessage* damage = static_cast<const DamageMessage*>(data);
			const int cause = static_cast<int>(damage->cause);
			if (!(damage->damage > 0.0f) || cause < DC_GUN || (cause > DC_MISSILE && cause != DC_MINE))
			{
				break;
			}

			SystemInfo* system = GetSystemInfo(damage->system);
			unsigned int type;
			if (pub::SpaceObj::GetType(damage->object, type) != 0 ||
				!CanSendGcsLine(6, system, damage->inflictor, damage->object))
			{
				break;
			}

			float health;
			pub::SpaceObj::GetRelativeHealth(damage->object, health);
			if (health < 1.0f)
			{
				AddGcsHistory(6, system, damage->inflictor, damage->object);

				GcsCombatEvent event(system, 6);
				event.sender = damage->inflictor;
				event.receiver = damage->object;
				event.health = health;
				GcsManager::instance.handle(&event);
			}
		}
		break;

	// A ship is about to die: its last words; the fuse burns as long as they
	// last.
	case CONTROLLER_MSG_DEATH_FUSE:
		{
			DeathFuseMessage* fuse = static_cast<DeathFuseMessage*>(data);
			SystemInfo* system = GetSystemInfo(fuse->system);
			if (system->find_ship(fuse->object) != nullptr && CanSendGcsLine(7, system, 0, fuse->object))
			{
				GcsCombatEvent event(system, 7);
				event.receiver = fuse->object;
				fuse->time = GcsManager::instance.handle(&event);
				AddGcsHistory(7, system, 0, fuse->object);
			}
		}
		break;

	// A ship was destroyed by another: the killer brags. A player's ship
	// brags about an NPC ship only if the NPC's faction is hostile to it.
	case CONTROLLER_MSG_OBJECT_DESTROYED:
		{
			const ObjectDestroyedMessage* destroyed = static_cast<const ObjectDestroyedMessage*>(data);
			if (destroyed->type != FUSE)
			{
				break;
			}

			SystemInfo* system = GetSystemInfo(destroyed->system);
			NpcDirectives* killer = system->find_ship(destroyed->killer);
			NpcDirectives* victim = system->find_ship(destroyed->object);
			if (killer == nullptr)
			{
				break;
			}

			if (victim != nullptr && FindPlayerByShip(killer->get_id()) != nullptr &&
				FindPlayerByShip(victim->get_id()) == nullptr)
			{
				float attitude = 0.0f;
				pub::Reputation::GetGroupFeelingsTowards(killer->rep->get_rep(), victim->rep->get_affiliation(), attitude);
				if (attitude >= ATTITUDE_NEUTRAL_MIN)
				{
					break;
				}
			}

			if (CanSendGcsLine(7, system, destroyed->killer, destroyed->object))
			{
				GcsCombatEvent event(system, 7);
				event.sender = destroyed->killer;
				GcsManager::instance.handle(&event);
				AddGcsHistory(7, system, destroyed->killer, destroyed->object);
			}
		}
		break;

	case CONTENT_MSG_COMBAT_DRIFT:
		{
			const ShipSystemMessage* drift = static_cast<const ShipSystemMessage*>(data);
			SystemInfo* system = GetSystemInfo(drift->system);
			if (CanSendGcsLine(13, system, drift->ship, 0))
			{
				HandleCombatEvent(system, 13, drift->ship, 0);
			}
		}
		break;

	case CONTENT_MSG_COMBAT_STATE:
		{
			const CombatStateMessage* state = static_cast<const CombatStateMessage*>(data);
			SystemInfo* system = GetSystemInfo(state->system);
			switch (state->type)
			{
			case 0:
				if (CanSendGcsLine(9, system, state->sender, state->receiver))
				{
					HandleCombatEvent(system, 9, state->sender, state->receiver);
				}
				break;

			case 1:
			case 2:
				if (CanSendGcsLine(11, system, state->sender, state->receiver))
				{
					unsigned int type;
					pub::SpaceObj::GetType(state->sender, type);
					if (type & OBJ_SHIPS)
					{
						AddGcsHistory(11, system, state->sender, state->receiver);

						GcsCombatEvent event(system, 11);
						event.detail = state->type;
						event.sender = state->sender;
						event.receiver = state->receiver;
						GcsManager::instance.handle(&event);
					}
				}
				break;

			case 3:
			case 4:
				if (CanSendGcsLine(10, system, state->sender, state->receiver))
				{
					AddGcsHistory(10, system, state->sender, state->receiver);

					GcsCombatEvent event(system, 10);
					event.detail = state->type;
					event.sender = state->sender;
					event.receiver = state->receiver;
					GcsManager::instance.handle(&event);
				}
				break;
			}
		}
		break;

	case CONTENT_MSG_HELP:
	case CONTENT_MSG_INSIGHTS:
		{
			const int kind = message == CONTENT_MSG_HELP ? 12 : 8;
			const ShipObjectMessage* pair = static_cast<const ShipObjectMessage*>(data);
			SystemInfo* system = GetSystemInfo(pair->system);
			if (CanSendGcsLine(kind, system, pair->ship, pair->object))
			{
				HandleCombatEvent(system, kind, pair->ship, pair->object);
			}
		}
		break;

	case CONTENT_MSG_FLEE:
		{
			const ShipObjectMessage* flee = static_cast<const ShipObjectMessage*>(data);
			SystemInfo* system = GetSystemInfo(flee->system);
			if (CanSendGcsLine(14, system, flee->ship, 0))
			{
				AddGcsHistory(14, system, flee->ship, 0);

				GcsCombatEvent event(system, 14);
				event.sender = flee->ship;
				event.detail = static_cast<int>(flee->object);
				GcsManager::instance.handle(&event);
			}
		}
		break;

	case CONTENT_MSG_FRIENDLY_FIRE:
		{
			const AngerMessage* fire = static_cast<const AngerMessage*>(data);
			if (fire->hostile == 0)
			{
				SystemInfo* system = GetSystemInfo(fire->system);
				if (CanSendGcsLine(15, system, fire->playerShip, fire->object))
				{
					HandleCombatEvent(system, 15, fire->playerShip, fire->object);
				}
			}
		}
		break;

	case CONTENT_MSG_NEW_LEADER:
		{
			// The new leader of a group and the old one.
			NpcShip* const* ships = static_cast<NpcShip* const*>(data);
			NpcShip* leader = ships[0];
			SystemInfo* system = leader->get_system();
			if (leader->is_space_pop() && InGroup(leader) &&
				CanSendGcsLine(16, system, leader->get_id(), ships[1]->get_id()))
			{
				HandleCombatEvent(system, 16, leader->get_id(), ships[1]->get_id());
			}
		}
		break;
	}
}

// ---- Chatter ------------------------------------------------------------

// On each heartbeat every player in space has a small chance that an idle
// NPC ship of the random population within 2500 m starts to talk (the
// other players near that NPC are not picked on the same heartbeat).
void GcsChatterHandler::handle(int message, void*)
{
	if (message != CONTROLLER_MSG_HEARTBEAT)
	{
		return;
	}

	VectorSet<MPlayer*> talked;
	for (std::map<unsigned int, MPlayer*>::iterator it = g_players.begin(); it != g_players.end(); ++it)
	{
		MPlayer* player = it->second;
		if (!player->has_ship() || talked.contains(player) || !RandomChance(CHATTER_CHANCE))
		{
			continue;
		}

		PlayerShip* ship = player->get_ship();
		if (!CanSendGcsLine(25, ship->get_system(), 0, ship->get_id()))
		{
			continue;
		}

		SystemInfo* system = ship->get_system();
		std::vector<NpcShip*> candidates;
		candidates.reserve(system->ships.size());
		for (NpcShip* npc : system->ships)
		{
			if (npc->is_space_pop() && !IsFollower(npc) && !npc->is_in_combat())
			{
				candidates.push_back(npc);
			}
		}

		NpcShip* partner = nullptr;
		const Vector position = ship->get_position();
		while (partner == nullptr && !candidates.empty())
		{
			std::vector<NpcShip*>::iterator candidate = candidates.begin() + RandomIndex(static_cast<int>(candidates.size()));
			const Vector npc_position = (*candidate)->get_position();
			if ((position - npc_position).magnitude_squared() < CHATTER_DISTANCE_SQUARED && !IsGroupTalking(*candidate))
			{
				partner = *candidate;
				for (std::map<unsigned int, MPlayer*>::iterator other = g_players.begin(); other != g_players.end(); ++other)
				{
					if (!talked.contains(other->second) && other->second->has_ship() &&
						(other->second->get_ship()->get_position() - npc_position).magnitude_squared() < CHATTER_DISTANCE_SQUARED)
					{
						talked.insert(other->second);
					}
				}
			}
			else
			{
				candidates.erase(candidate);
			}
		}

		if (partner == nullptr)
		{
			continue;
		}

		AddGcsHistory(25, ship->get_system(), partner->get_id(), ship->get_id());

		GcsChatterEvent event(system, partner);
		if (RandomChance(CHATTER_RUMOR_CHANCE))
		{
			event.variant = 2;
		}
		else if (RandomChance(CHATTER_WING_CHANCE))
		{
			event.variant = 1;
		}
		else
		{
			event.variant = 0;
		}
		GcsManager::instance.handle(&event);
	}
}
