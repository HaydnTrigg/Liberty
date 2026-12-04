#include <Server/ControllerMessages.h>
#include <Server/Space/SpaceMessages.h>

#include "GcsClasses.h"
#include "SpaceSupport/SpaceSupport.h"

/*
 * SpaceSupport.cpp
 *
 * The SpaceSupport object: the content object of space. It hands the
 * controller messages of the space objects to the comm line handlers (GCS),
 * the delayed AI events of the NPC ships, the docking (DockDenial), the trade
 * lanes (TradelaneActivate), the attitudes (RepAttitudes) and the systems
 * (SystemInfo), and on every message to the behaviours of the guided ships.
 * Its heartbeat updates the NPC ships of the systems, the dock reservations,
 * the ships waiting to be created, the attitudes, the players' ships and the
 * comm manager.
 */

// The source of the timer ids (NextTimerId), the controller id of the object
// and the switches of the mission scripts and ZonePopulation it keeps.
unsigned int g_next_timer_id = 1;
unsigned int g_space_support_id = 0;
bool g_att_clamp = false;
bool g_scan_clamp = false;
float g_spawn_chance = 0.0f;

// The comm manager and the handlers of the comm lines, the dock requests,
// the requests waiting for a free dock and the ships whose behaviour hears
// the messages.
GcsManager GcsManager::instance;
GcsHandlerList SpaceSupport::gcs_handlers;
std::list<DockReservation> SpaceSupport::dock_requests;
std::list<DockReservation> SpaceSupport::dock_queue;
std::list<NpcShip*> SpaceSupport::behavior_ships;

const char SpaceSupport::NAME[] = "SpaceSupport";

namespace
{
	// The interval of the heartbeat. The updates of the systems and the
	// attitudes are given it, not the time that passed (as shipped).
	const float HEARTBEAT_INTERVAL = 1.0f;

	// The intervals of the comm line kinds (seconds).
	const float GCS_DOCK_INTERVAL = 12.0f;
	const float GCS_CHATTER_INTERVAL = 30.0f;
	const float GCS_COMBAT_INTERVAL = 3.0f;
	const float GCS_DEFAULT_INTERVAL = 15.0f;

	// The music a player hears when his ship is destroyed.
	const char MUSIC_DEATH[] = "music_death";

	// The timer that ends the death music. As shipped, nothing sets it.
	const unsigned int music_timer = NextTimerId();

	// The heartbeat: the NPC ships of the systems and the spawned solars, the
	// dock reservations, the ships waiting to be created, the attitudes, the
	// players' ships and the comm manager.
	void UpdateSpace(float delta)
	{
		std::map<unsigned int, SystemInfo>& systems = GetSystemInfos();

		for (std::map<unsigned int, SystemInfo>::iterator it = systems.begin(); it != systems.end(); ++it)
		{
			it->second.update_ships(HEARTBEAT_INTERVAL);
		}
		for (std::map<unsigned int, SystemInfo>::iterator it = systems.begin(); it != systems.end(); ++it)
		{
			it->second.despawn_far_solars(HEARTBEAT_INTERVAL);
		}

		UpdateDockReservations();
		CreateQueuedShips();
		UpdateRepAttitudes(HEARTBEAT_INTERVAL);

		for (std::map<unsigned int, MPlayer*>::iterator it = g_players.begin(); it != g_players.end(); ++it)
		{
			if (it->second->ship != nullptr)
			{
				it->second->ship->update(delta);
			}
		}
		GcsManager::instance.update(delta);
	}

	// A ship was destroyed: it leaves the maneuvers, the trade lanes, the
	// groups, the queues, the gate locks and the docks; an NPC ship killed by
	// a player may drop more loot and a player killed hears the death music.
	void ShipDestroyed(SpaceSupport* support, ObjectDestroyedMessage* destroyed)
	{
		const unsigned int ship = destroyed->object;

		for (std::map<unsigned int, MPlayer*>::iterator it = g_players.begin(); it != g_players.end(); ++it)
		{
			if (static_cast<unsigned int>(it->second->get_maneuver_target()) == ship)
			{
				it->second->set_maneuver_target(0);
			}
		}

		SystemInfo* system = GetSystemInfo(destroyed->system);

		if (system != nullptr)
		{
			NpcDirectives* npc = system->find_ship(ship);

			if (npc != nullptr)
			{
				if (npc->in_trade_lane())
				{
					unsigned int ring;
					unsigned int lane;

					npc->get_lane_rings(ring, lane);
					system->leave_trade_lane(ship, ring);
				}

				// find_ship gives the players' ships too.
				NpcShip* npc_ship = npc->is_npc_ship() ? static_cast<NpcShip*>(npc) : nullptr;
				bool replaced = false;

				if (destroyed->type == FUSE)
				{
					unsigned int player;
					unsigned int any;

					// The phantom loot only when a player did the most damage.
					npc->get_top_threats(player, any);
					if (player != 0 && player == any)
					{
						support->make_loot(system, npc->id, destroyed->loot, true);
					}
					else
					{
						destroyed->loot.equip.clear();
					}

					support->on_kill(npc, player != 0 ? player : destroyed->killer);
					if (npc_ship != nullptr)
					{
						replaced = support->replace_leader(system, npc_ship);
					}

					MPlayer* killer = FindPlayerByShip(destroyed->killer);

					if (killer != nullptr)
					{
						killer->add_ship_kill(npc->ship_arch);
					}
				}

				if (npc_ship != nullptr && !replaced && npc_ship->get_behavior() != nullptr)
				{
					npc_ship->behavior->set_owner(nullptr);
				}
			}
		}

		if (destroyed->ownerPlayer != 0 && destroyed->type == FUSE)
		{
			pub::Audio::Tryptich music;

			music.overrideMusic = pub::GetNicknameId(MUSIC_DEATH);
			music.playOnce = true;
			pub::Audio::SetMusic(destroyed->ownerPlayer, music);
		}

		NpcShipQueue::ships.erase(ship);
		UnlockGateForNpcs(ship);
		UnlockGate(ALL_OBJECTS, ship);
		if (system != nullptr)
		{
			system->remove_ship(ship, true);
			system->remove_solar(ship);
		}
		CancelDock(ship, 0, false);

		for (std::vector<DockActivation>::iterator it = DockState::pending_activations.begin();
			it != DockState::pending_activations.end(); ++it)
		{
			if (it->object == ship)
			{
				DockState::pending_activations.erase(it);
				break;
			}
		}
		for (std::vector<DockActivation>::iterator it = DockState::activations.begin(); it != DockState::activations.end();
			++it)
		{
			if (it->object == ship)
			{
				DockState::activations.erase(it);
				break;
			}
		}
	}

	// A player's ship launched: its dock is reserved until it is clear, the
	// station hails it and its launch is told to the comm manager. In
	// multiplayer the solars of the system first take the player's
	// reputation with their factions as their attitude.
	void PlayerLaunched(SpaceSupport* support, const PlayerLaunchedMessage* launched)
	{
		if (!pub::SinglePlayer())
		{
			const ControllerArgs args = { launched->system, launched->client };

			support->update_solar_attitudes(&args);
		}

		unsigned int type;

		if (pub::SpaceObj::GetType(launched->dockObject, type) != 0 || (type & DOCK_OBJECT_TYPES) == 0)
		{
			return;
		}

		DockReservation reservation;

		reservation.system = launched->system;
		reservation.target = launched->dockObject;
		reservation.index = launched->dockIndex;
		pub::Player::GetShip(launched->client, reservation.ship);
		reservation.at_point = true;
		SpaceSupport::dock_requests.push_back(reservation);

		if ((type & LAUNCH_HAIL_TYPES) != 0)
		{
			static_cast<GcsPhantomHandler*>(GetGcsHandler(0))->add(reservation.ship, ANY_PHANTOM, LAUNCH_HAIL_DELAY);
		}

		GcsLaunchEvent event(GetSystemInfo(launched->system));
		pub::SpaceObj::TerminalInfo terminal;

		pub::SpaceObj::GetTerminalInfo(reservation.target, reservation.index, terminal);
		event.dock_type = terminal.type;
		event.sender = reservation.target;
		event.receiver = reservation.ship;
		event.number = reservation.index;
		GcsManager::instance.handle(&event);
	}

	// A player's ship is in the system: the ship forgets its threats; a ship
	// that came out of an airlock gate keeps it reserved until it is clear.
	void PlayerEntered(const SystemEnterMessage* entered)
	{
		SystemInfo* system = GetSystemInfo(entered->system);

		if (system != nullptr)
		{
			MPlayer* player = FindPlayer(entered->client);

			system->add_player(player);
			if (player->ship != nullptr)
			{
				player->ship->being_scanned = false;
				player->ship->reset_threats();
			}
		}

		unsigned int type;

		if (entered->gate != 0 && pub::SpaceObj::GetType(entered->gate, type) == 0 && (type & OBJ_AIRLOCK_GATE) != 0)
		{
			DockReservation reservation;

			reservation.system = entered->system;
			reservation.target = entered->gate;
			reservation.index = 0;
			pub::Player::GetShip(entered->client, reservation.ship);
			reservation.at_point = true;
			SpaceSupport::dock_requests.push_back(reservation);
		}
	}

	// A player's ship left the system: the queued ships go if no player is
	// left there, and a dock reservation in another system is given up.
	void PlayerLeft(const SystemExitMessage* left)
	{
		if (IsNullID(left->system) || !HasPlayersInSystem(left->system))
		{
			NpcShipQueue::ships.clear();
		}

		SystemInfo* system = GetSystemInfo(left->system);

		if (system == nullptr)
		{
			return;
		}

		MPlayer* player = FindPlayer(left->client);

		if (player->ship != nullptr)
		{
			std::list<DockReservation>::iterator it = FindDockEntry(SpaceSupport::dock_requests, player->ship->id);

			if (it != SpaceSupport::dock_requests.end() && it->system != left->toSystem)
			{
				ReleaseDockReservation(it);
			}
		}
		system->remove_player(player);
	}
}

SpaceSupport::SpaceSupport(unsigned int id)
{
	g_space_support_id = id;
	pub::Controller::SetHeartbeatInterval(g_space_support_id, HEARTBEAT_INTERVAL);
	init_gcs();
}

// The handlers of the comm lines (phantoms, lines, chatter) and the settings
// of the line kinds.
void SpaceSupport::init_gcs()
{
	gcs_handlers.add(0);
	gcs_handlers.add(1);
	gcs_handlers.add(2);

	SetGcsInterval(2, GCS_DOCK_INTERVAL);
	SetGcsInterval(25, GCS_CHATTER_INTERVAL);
	SetGcsDefaultInterval(GCS_DEFAULT_INTERVAL);
	SetGcsChance(7, 0.4f);
	SetGcsChance(6, 0.05f);
	SetGcsInterval(6, GCS_COMBAT_INTERVAL * 2);
	SetGcsInterval(7, 0.0f);
	SetGcsInterval(8, GCS_COMBAT_INTERVAL * 2);
	SetGcsInterval(9, GCS_COMBAT_INTERVAL);
	SetGcsInterval(10, GCS_COMBAT_INTERVAL);
	SetGcsInterval(11, GCS_COMBAT_INTERVAL);
	SetGcsInterval(13, GCS_COMBAT_INTERVAL);
	SetGcsInterval(14, GCS_COMBAT_INTERVAL);
	SetGcsInterval(15, GCS_COMBAT_INTERVAL);
	SetGcsInterval(16, GCS_COMBAT_INTERVAL);

	static const int MISSION_KINDS[] = { 6, 7, 8, 10, 11, 13, 14, 15, 16 };

	for (int kind : MISSION_KINDS)
	{
		AddGcsSenderKind(kind);
		AddGcsReceiverKind(kind);
	}
}

void SpaceSupport::handle_message(int message, const void* data)
{
	switch (message)
	{
	case CONTROLLER_MSG_DAMAGE:
	case CONTROLLER_MSG_HAIL:
	case CONTROLLER_MSG_HEARTBEAT:
	case CONTROLLER_MSG_PHANTOM_ENTER:
	case CONTROLLER_MSG_PHANTOM_LEAVE:
	case CONTROLLER_MSG_DEATH_FUSE:
	case CONTROLLER_MSG_OBJECT_DESTROYED:
	case CONTROLLER_MSG_TIMER_EXPIRED:
	case CONTENT_MSG_COMBAT_STATE:
	case CONTENT_MSG_COMBAT_DRIFT:
	case CONTENT_MSG_HELP:
	case CONTENT_MSG_FLEE:
	case CONTENT_MSG_FRIENDLY_FIRE:
	case CONTENT_MSG_NEW_LEADER:
	case CONTENT_MSG_INSIGHTS:
		gcs_handlers.receive(message, const_cast<void*>(data));
		break;
	}

	if (message == CONTROLLER_MSG_COMM_COMPLETE || message == CONTROLLER_MSG_OBJECT_DESTROYED ||
		message == CONTROLLER_MSG_TIMER_EXPIRED)
	{
		NpcShipEvents::instance.receive(message, data);
	}

	switch (message)
	{
	case CONTROLLER_MSG_HEARTBEAT:
		UpdateSpace(*static_cast<const float*>(data));
		break;

	case CONTROLLER_MSG_TIMER_EXPIRED:
	{
		const pub::Controller::TimerExpired* timer = static_cast<const pub::Controller::TimerExpired*>(data);

		if (timer->id == music_timer)
		{
			pub::Audio::CancelMusic(static_cast<unsigned int>(reinterpret_cast<uintptr_t>(timer->data)));
		}
		else
		{
			ReleaseNames(*timer);
			static_cast<TimerMessageRouter*>(g_message_router)->timer_expired(*timer);
		}
		break;
	}

	case CONTROLLER_MSG_DAMAGE:
	{
		const DamageMessage* damage = static_cast<const DamageMessage*>(data);

		on_damage(damage);

		NpcDirectives* victim = GetSystemInfo(damage->system)->find_ship(damage->object);

		if (victim != nullptr)
		{
			victim->add_threat(damage->inflictor, damage->damage);
		}
		break;
	}

	case CONTROLLER_MSG_EQUIPMENT_LOOT:
		player_loot(static_cast<EquipLootMessage*>(const_cast<void*>(data)));
		break;

	case CONTROLLER_MSG_OBJECT_DESTROYED:
		// The loot is changed in place: Server.dll drops what is left of it.
		ShipDestroyed(this, static_cast<ObjectDestroyedMessage*>(const_cast<void*>(data)));
		break;

	case CONTROLLER_MSG_COMM_COMPLETE:
	{
		const CommCompleteMessage* done = static_cast<const CommCompleteMessage*>(data);
		SystemInfo* system = GetSystemInfo(done->system);

		if (system != nullptr)
		{
			system->cancel_comm(done->arg1, done->arg2, done->arg3);
		}
		GcsManager::instance.comm_done(*done);
		break;
	}

	case CONTROLLER_MSG_FORMATION_REQUEST:
	{
		const ShipRequestMessage* request = static_cast<const ShipRequestMessage*>(data);
		SystemInfo* system = GetSystemInfo(request->system);
		const int response = JoinFormation(request->ship, request->target, system);

		if (response == 0)
		{
			NpcDirectives* npc = system->find_ship(request->ship);

			UpdateFormation(npc);
			pub::SpaceObj::FormationResponse(request->ship, static_cast<FORMATION_RTYPE>(0));
			FollowLeaderDock(npc);
		}
		else
		{
			pub::SpaceObj::FormationResponse(request->ship, static_cast<FORMATION_RTYPE>(response));
		}
		break;
	}

	case CONTROLLER_MSG_FORMATION_CANCEL:
	{
		const ShipRequestMessage* request = static_cast<const ShipRequestMessage*>(data);
		SystemInfo* system = GetSystemInfo(request->system);

		LeaveLeader(system->find_ship(request->ship));
		UpdateFormation(system->find_ship(request->ship));
		if (pub::SinglePlayer())
		{
			MPlayer* player = FindPlayerByShip(request->ship);

			// The player's ship no longer flies the formation maneuver.
			if (player != nullptr && player->get_maneuver() == 10)
			{
				player->set_maneuver(0);
			}
		}
		break;
	}

	case CONTROLLER_MSG_DOCKED:
	{
		const DockedMessage* docked = static_cast<const DockedMessage*>(data);

		if (docked->landed)
		{
			CancelDock(docked->ship, 0, false);
		}
		else
		{
			// Moored: the reservation holds until the ship leaves; the bay
			// closes.
			std::list<DockReservation>::iterator it = FindDockEntry(dock_requests, docked->ship);

			if (it != dock_requests.end())
			{
				it->at_point = true;
				SetDockActivation(it->target, it->index, false);
				UpdateDockReservations();
			}
		}
		break;
	}

	case CONTROLLER_MSG_JUMP_OUT:
	{
		const JumpOutMessage* jump = static_cast<const JumpOutMessage*>(data);
		SystemInfo* system = GetSystemInfo(jump->system);

		if (system == nullptr)
		{
			break;
		}
		DockFollowers(system->get_id(), jump->ship, true, false);
		SetShipLights(jump->ship, false, false, nullptr);

		std::list<DockReservation>::iterator it = FindDockEntry(dock_requests, jump->ship);

		if (it != dock_requests.end())
		{
			ReleaseDockReservation(it);
			UpdateDockReservations();
		}
		break;
	}

	case CONTROLLER_MSG_SHIP_JUMPED:
	{
		// An NPC ship through a gate is gone.
		const ShipJumpedMessage* jumped = static_cast<const ShipJumpedMessage*>(data);
		SystemInfo* system = GetSystemInfo(jumped->system);

		if (system != nullptr && system->find_npc_ship(jumped->ship) != nullptr)
		{
			pub::SpaceObj::Destroy(jumped->ship, VANISH);
		}
		break;
	}

	case CONTROLLER_MSG_SYSTEM_EXIT:
		PlayerLeft(static_cast<const SystemExitMessage*>(data));
		break;

	case CONTROLLER_MSG_SYSTEM_ENTER:
		PlayerEntered(static_cast<const SystemEnterMessage*>(data));
		break;

	case CONTROLLER_MSG_DOCK_REQUEST:
	{
		DockRequestMessage* request = static_cast<DockRequestMessage*>(const_cast<void*>(data));
		std::list<DockReservation>::iterator it = FindDockEntry(dock_requests, request->ship);

		if (it != dock_requests.end())
		{
			ReleaseDockReservation(it);
		}
		request_dock(request);
		break;
	}

	case CONTROLLER_MSG_DOCK_CANCEL:
	{
		const ShipRequestMessage* request = static_cast<const ShipRequestMessage*>(data);

		CancelDock(request->ship, request->target, true);
		break;
	}

	case CONTROLLER_MSG_LAUNCH_COMPLETE:
	{
		const ShipEventMessage* launch = static_cast<const ShipEventMessage*>(data);
		std::list<DockReservation>::iterator it = FindDockEntry(dock_requests, launch->ship);

		if (it != dock_requests.end())
		{
			ReleaseDockReservation(it);
		}
		break;
	}

	case CONTROLLER_MSG_LANE_REQUEST:
		request_lane(static_cast<LaneRequestMessage*>(const_cast<void*>(data)));
		break;

	case CONTROLLER_MSG_LANE_CANCEL:
		deactivate_lane(static_cast<LaneRequestMessage*>(const_cast<void*>(data)));
		break;

	case CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
	{
		const ShipDestroyedMessage* destroyed = static_cast<const ShipDestroyedMessage*>(data);

		if (IsNullID(destroyed->system) || !HasPlayersInSystem(destroyed->system))
		{
			NpcShipQueue::ships.clear();
		}

		SystemInfo* system = GetSystemInfo(destroyed->system);

		if (system != nullptr)
		{
			system->player_changed(FindPlayer(destroyed->client));
		}
		break;
	}

	case CONTROLLER_MSG_PLAYER_LAUNCHED:
		PlayerLaunched(this, static_cast<const PlayerLaunchedMessage*>(data));
		break;

	case CONTROLLER_MSG_FREE_TERMINAL:
	{
		// The terminal a player launches from: a free one of the object.
		const FreeTerminalMessage* request = static_cast<const FreeTerminalMessage*>(data);
		unsigned int ship;

		pub::Player::GetShipID(request->client, ship);

		VectorSet<unsigned int> classes;

		if (GetShipClasses(ship, classes))
		{
			int terminal = pub::SinglePlayer() ? 0 : -1;

			if (PickDockPoint(classes, request->object, nullptr, terminal) == 4)
			{
				pub::ReportFreeTerminal(request->object, terminal);
			}
		}
		break;
	}

	case CONTROLLER_MSG_SYSTEM_UNLOADED:
		GetSystemInfo(*static_cast<const unsigned int*>(data))->deactivate();
		DockState::activations.clear();
		break;

	case CONTROLLER_MSG_SYSTEM_LOADED:
		GetSystemInfo(*static_cast<const unsigned int*>(data))->activate();
		break;

	case CONTROLLER_MSG_MANEUVER:
	{
		const ManeuverMessage* maneuver = static_cast<const ManeuverMessage*>(data);
		MPlayer* player = FindPlayer(maneuver->client);

		if (player != nullptr)
		{
			player->set_maneuver(maneuver->maneuver);
			player->set_maneuver_target(maneuver->ship);
		}
		break;
	}

	case CONTENT_MSG_FRIENDLY_FIRE:
	{
		// A player's ship that turned an object of its own group hostile
		// leaves the group.
		const AngerMessage* anger = static_cast<const AngerMessage*>(data);
		SystemInfo* system = GetSystemInfo(anger->system);

		if (system != nullptr && anger->hostile == 1)
		{
			NpcDirectives* player_ship = system->find_ship(anger->playerShip);
			NpcDirectives* object = system->find_ship(anger->object);

			if (player_ship != nullptr && object != nullptr && FindPlayerByShip(anger->playerShip) != nullptr &&
				player_ship->leader == object->leader)
			{
				BreakFormation(player_ship);
			}
		}
		break;
	}

	case CONTENT_MSG_NPC_CREATED:
		UpdateFormation(static_cast<NpcShip*>(*static_cast<ObjDistance* const*>(data)));
		break;
	}

	if (message == CONTROLLER_MSG_SYSTEM_LOADED || message == CONTROLLER_MSG_SYSTEM_UNLOADED)
	{
		gcs_handlers.receive(message, const_cast<void*>(data));
	}
	if (message != CONTENT_MSG_JUMPGATE_ACTIVATED)
	{
		UpdateDockActivations();
	}

	// The behaviours of the guided ships; a guide that let its ship go left
	// a null entry behind.
	for (std::list<NpcShip*>::iterator it = behavior_ships.begin(); it != behavior_ships.end(); ++it)
	{
		if (*it != nullptr)
		{
			(*it)->update_behavior(message, data);
		}
	}
	for (std::list<NpcShip*>::iterator it = behavior_ships.begin(); it != behavior_ships.end();)
	{
		if (*it == nullptr)
		{
			it = behavior_ships.erase(it);
		}
		else
		{
			++it;
		}
	}
}
