#include <math.h>
#include <stddef.h>

#include <vector>

#include <Common/ObjectType.h>
#include <Server/FLNetTypes.h>
#include <Server/Space/SpaceMessages.h>

#include "ContentClasses.h"
#include "MissionBases.h"
#include "PlayerClasses.h"

/*
 * GameSupport.cpp
 *
 * GameSupport, the content object every game has. Created, it makes the
 * content message router and reads the global data files; it keeps the
 * players' mission records (g_players) up to date with Server.dll's
 * controller messages - the player's base, room, system and ship, his saved
 * game, his statistics -, counts the game time, writes and reads the save
 * game data of the bases, gates and systems, and answers the best path
 * requests of the clients' navigation maps.
 */

namespace
{
	// The game time and the serial counter.
	double s_game_time = 0.0;
	unsigned int s_serial_number = 0;

	// ---- What pub::Player::ReturnBestPath sends the client ----------------

	// The most points of a path through several systems.
	const size_t MAX_PATH_POINTS = 99;

	// The most waypoints of the path through one system, the radius of its
	// end.
	const int MAX_WAYPOINTS = 25;
	const float PLAYER_PATH_RADIUS = 500.0f;
	const float PATH_RADIUS = 1.0f;

	// The best path within one system.
	void SendSystemPath(const BestPathMessage* request)
	{
		BestPath answer;
		answer.id = request->id;
		SystemInfo* system = GetSystemInfo(request->fromSystem);
		if (system == nullptr)
		{
			answer.failed = true;
			pub::Player::ReturnBestPath(request->client, answer);
			return;
		}
		system->load(false);

		std::list<GuideWaypoint> path;
		const bool found = FindPlayerPath(request->client, system, request->from, request->to, path, MAX_WAYPOINTS,
			PLAYER_PATH_RADIUS, true);

		// Each waypoint gives its start (unless it is the end of the one
		// before, or the first point of the path without a ring) and its end.
		answer.failed = !found;
		Vector last;
		last.zero();
		for (const GuideWaypoint& waypoint : path)
		{
			if (!(last == waypoint.start) && (!answer.waypoints.empty() || waypoint.start_ring != 0))
			{
				answer.waypoints.push_back(BestPathWaypoint{ waypoint.start, waypoint.start_ring, request->fromSystem });
			}
			answer.waypoints.push_back(BestPathWaypoint{ waypoint.end, waypoint.end_ring, request->fromSystem });
			last = waypoint.end;
		}
		pub::Player::ReturnBestPath(request->client, answer);
		system->unload();
	}

	// The best path through several systems: the jump gates of the shortest
	// legal path (one locked for the player fails the path) and the way
	// through each system.
	void SendGatePath(const BestPathMessage* request)
	{
		BestPath answer;
		answer.id = request->id;
		const SystemPath systems = GetSystemPath(request->fromSystem, request->toSystem, CONNECTION_JUMP_GATE);
		VectorSet<unsigned int> locked;
		GetLockedGates(request->client, locked);

		if (systems.size() < 2)
		{
			answer.failed = true;
			pub::Player::ReturnBestPath(request->client, answer);
			return;
		}

		bool failed = false;
		SystemPath::const_iterator next = systems.begin();
		++next;
		unsigned int current = request->fromSystem;
		unsigned int previous = current;
		do
		{
			unsigned int next_system;
			if (next != systems.end())
			{
				next_system = *next++;
			}
			else
			{
				next_system = request->toSystem;
			}

			SystemInfo* system = GetSystemInfo(current);
			if (system == nullptr)
			{
				failed = true;
				break;
			}
			system->load(false);

			Vector from;
			if (current == request->fromSystem)
			{
				from = request->from;
			}
			else
			{
				const unsigned int entry = GetNextJump(current, previous, CONNECTION_JUMP_GATE);
				GetJumpPosition(current, entry, from);
				if (locked.contains(entry))
				{
					system->unload();
					failed = true;
					break;
				}
			}

			Vector to;
			bool to_jump = false;
			unsigned int jump = 0;
			if (current == request->toSystem)
			{
				to = request->to;
			}
			else
			{
				jump = GetNextJump(current, next_system, CONNECTION_JUMP_GATE);
				GetJumpPosition(current, jump, to);
				to_jump = true;
			}

			std::list<GuideWaypoint> path;
			if (!PlanWaypoints(system, from, to, path, MAX_WAYPOINTS, PATH_RADIUS, false))
			{
				system->unload();
				failed = true;
				break;
			}

			// A waypoint gives up to two points.
			std::vector<BestPathWaypoint>& points = answer.waypoints;
			const size_t first = points.size();
			Vector last;
			last.zero();
			for (const GuideWaypoint& waypoint : path)
			{
				if (points.size() >= MAX_PATH_POINTS - 1)
				{
					break;
				}

				if (!(last == waypoint.start) && (!points.empty() || waypoint.start_ring != 0))
				{
					points.push_back(BestPathWaypoint{ waypoint.start, waypoint.start_ring, current });
				}
				points.push_back(BestPathWaypoint{ waypoint.end, waypoint.end_ring, current });
				last = waypoint.end;
			}

			// The last point of the way through the system is its gate.
			if (points.size() > first && to_jump)
			{
				points.back().object = jump;
			}

			system->unload();

			if (current == next_system)
			{
				break;
			}
			previous = current;
			current = next_system;
		}
		while (answer.waypoints.size() < MAX_PATH_POINTS - 1);

		answer.failed = failed;
		if (failed)
		{
			answer.waypoints.clear();
		}
		pub::Player::ReturnBestPath(request->client, answer);
	}

	// ---- What pub::Player::ReturnPlayerStats sends the client -------------

	// The feelings of a reputation towards every group (0 where there is
	// none).
	class GroupFeelings : public pub::Reputation::Enumerator
	{
	public:
		GroupFeelings(int rep) : rep(rep)
		{
		}

		bool process(unsigned int group) override
		{
			FLPACKET_REPRELATION entry;
			entry.group = group;
			if (pub::Reputation::GetGroupFeelingsTowards(rep, group, entry.feeling) != 0)
			{
				entry.feeling = 0.0f;
			}
			feelings.push_back(entry);
			return true;
		}

		std::vector<FLPACKET_REPRELATION> feelings;
		int rep;
	};

	// The random mission types of the statistics. As shipped: type 7 counts
	// as completed only, type 6 not at all.
	const unsigned char RM_TYPE_COUNT = 6;
	const unsigned char RM_TYPE_COMPLETED_ONLY = 7;

	// The player's statistics - his mission record, rank, worth and
	// reputations - for the client.
	void SendPlayerStats(unsigned int client, MPlayer* player)
	{
		int rep = -1;
		pub::Player::GetRep(client, rep);
		GroupFeelings reputations(rep);
		pub::Reputation::EnumerateGroups(reputations);

		PlayerStats stats;
		stats.kills.resize(player->get_ship_kill_types());
		player->get_ship_kills(stats.kills.data());
		stats.missionsCompleted = player->get_rm_completed(RM_TYPE_COMPLETED_ONLY);
		for (unsigned char type = 0; type < RM_TYPE_COUNT; type++)
		{
			stats.missionsCompleted += player->get_rm_completed(type);
			stats.missionsAborted += player->get_rm_aborted(type);
			stats.missionsFailed += player->get_rm_failed(type);
		}
		stats.basesVisited = player->get_bases_visited();
		stats.holesVisited = player->get_holes_visited();
		stats.systemsVisited = player->get_systems_visited();
		stats.cashEarned = static_cast<float>(player->get_cash_earned());
		stats.timePlayed = static_cast<float>(player->get_time_played());

		if (pub::SinglePlayer())
		{
			pub::Player::GetRank(client, stats.rank);
		}
		else
		{
			float rank;
			pub::Reputation::GetRank(rep, rank);
			stats.rank = LegacyFtol(rank);
		}

		int cash;
		pub::Player::InspectCash(client, cash);
		float assets = 0.0f;
		pub::Player::GetAssetValue(client, assets);
		stats.worth = cash + LegacyFtol(assets);
		pub::Player::GetMoneyNeededToNextRank(client, stats.moneyToNextRank);

		stats.feelings = std::move(reputations.feelings);
		pub::Player::ReturnPlayerStats(client, stats);
	}

	// The ship of a player who launched becomes a directive NPC; a fighter or
	// a freighter gets that ship class as well.
	void CreatePlayerShip(unsigned int client)
	{
		PlayerShipInfo info;
		pub::Player::GetShip(client, info.ship);
		unsigned int archetype;
		pub::Player::GetShipID(client, archetype);
		info.ship_arch = archetype;
		GetShipClasses(archetype, info.members);

		MPlayer* player = FindPlayer(client);
		info.rep = player;
		info.system = player->get_system();

		unsigned int type;
		pub::SpaceObj::GetType(info.ship, type);
		if ((type & OBJ_FIGHTER) != 0)
		{
			info.members.insert(SHIPCLASS_FIGHTER);
		}
		else if ((type & OBJ_FREIGHTER) != 0)
		{
			info.members.insert(SHIPCLASS_FREIGHTER);
		}

		player->set_ship(new PlayerShip(&info));
	}

	// A ship enters a trade lane at 'ring1': it flies towards the end of the
	// lane that 'ring2' is on.
	void EnterTradeLane(const TradelaneMessage* message)
	{
		SystemInfo* system = GetSystemInfo(message->system);
		NpcDirectives* ship = system != nullptr ? system->find_ship(message->ship) : nullptr;
		SystemLane* lane;
		if (ship == nullptr || !system->find_trade_lane(message->ring1, lane))
		{
			return;
		}

		const unsigned int NONE = static_cast<unsigned int>(-1);
		unsigned int entry = NONE;
		unsigned int target = NONE;
		for (unsigned int i = 0; i < lane->rings.size(); i++)
		{
			if (lane->rings[i].ring == message->ring1)
			{
				entry = i;
				if (target != NONE)
				{
					break;
				}
			}
			else if (lane->rings[i].ring == message->ring2)
			{
				target = i;
				if (entry != NONE)
				{
					break;
				}
			}
		}

		if (entry < target)
		{
			ship->set_lane_rings(message->ring1, lane->rings.back().ring);
			system->enter_trade_lane(message->ring1, 1, ship->get_id());
		}
		else
		{
			ship->set_lane_rings(message->ring1, lane->rings.front().ring);
			system->enter_trade_lane(message->ring1, -1, ship->get_id());
		}
	}

	// A ship leaves a trade lane.
	void LeaveTradeLane(const TradelaneMessage* message)
	{
		SystemInfo* system = GetSystemInfo(message->system);
		NpcDirectives* ship = system != nullptr ? system->find_ship(message->ship) : nullptr;
		if (ship != nullptr)
		{
			ship->set_lane_rings(0, 0);
			system->leave_trade_lane(message->ship, message->ring1);
		}
	}

	// A player who left the game.
	void RemovePlayer(unsigned int client)
	{
		std::map<unsigned int, MPlayer*>::iterator it = g_players.find(client);
		if (it != g_players.end())
		{
			delete it->second;
			g_players.erase(it);
		}
	}
}

const char GameSupport::NAME[] = "GameSupport";

unsigned int NextSerialNumber()
{
	return ++s_serial_number;
}

double GetGameTime()
{
	return s_game_time;
}

double GetTimeDifference(const double& a, const double& b)
{
	if (a == -1.0 || b == -1.0)
	{
		return -1.0;
	}
	return fabs(a - b);
}

GameSupport::GameSupport(unsigned int id) : controller(id)
{
	pub::Controller::SetHeartbeatInterval(controller, 1.0f);

	// The router sets g_message_router itself.
	new TimerMessageRouter;
	LoadContentData();
}

GameSupport::~GameSupport()
{
	ClearContentData();
	delete static_cast<TimerMessageRouter*>(g_message_router);
}

void GameSupport::handle_message(int message, const void* data)
{
	switch (message)
	{
	case CONTROLLER_MSG_HEARTBEAT:
	{
		const float time = *static_cast<const float*>(data);
		s_game_time += time;
		for (const std::pair<const unsigned int, MPlayer*>& player : g_players)
		{
			player.second->add_time(time);
		}
		break;
	}

	case CONTROLLER_MSG_OBJECT_DESTROYED:
	{
		MPlayer* player = FindPlayerByShip(static_cast<const ObjectDestroyedMessage*>(data)->object);
		if (player != nullptr)
		{
			player->set_ship(nullptr);
			player->ship_destroyed = true;
		}
		break;
	}

	case CONTROLLER_MSG_TRADELANE_LEAVE:
		LeaveTradeLane(static_cast<const TradelaneMessage*>(data));
		break;

	case CONTROLLER_MSG_TRADELANE_ENTER:
		EnterTradeLane(static_cast<const TradelaneMessage*>(data));
		break;

	case CONTROLLER_MSG_SHIP_JUMPED:
	{
		const ShipJumpedMessage* jumped = static_cast<const ShipJumpedMessage*>(data);
		MPlayer* player = FindPlayerByShip(jumped->ship);
		if (player != nullptr)
		{
			player->ship->set_target(jumped->gate);
		}
		break;
	}

	case CONTROLLER_MSG_PLAYER_LAUNCHED:
		CreatePlayerShip(static_cast<const PlayerLaunchedMessage*>(data)->client);
		break;

	case CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
		FindPlayer(static_cast<const ShipDestroyedMessage*>(data)->client)->set_ship(nullptr);
		break;

	case CONTROLLER_MSG_SYSTEM_ENTER:
	{
		const SystemEnterMessage* enter = static_cast<const SystemEnterMessage*>(data);
		FindPlayer(enter->client)->set_system(enter->system);
		break;
	}

	case CONTROLLER_MSG_SYSTEM_EXIT:
		FindPlayer(static_cast<const SystemExitMessage*>(data)->client)->set_system(0);
		break;

	case CONTROLLER_MSG_BASE_ENTER:
	{
		const ControllerArgs* args = static_cast<const ControllerArgs*>(data);
		FindPlayer(args->client)->set_base(args->id);

		BaseInfo* base = FindBaseInfo(args->id);
		if (base != nullptr)
		{
			base->load(nullptr);
			base->add_client(args->client);
		}
		break;
	}

	case CONTROLLER_MSG_BASE_EXIT:
	{
		const ControllerArgs* args = static_cast<const ControllerArgs*>(data);
		BaseInfo* base = FindBaseInfo(args->id);
		MPlayer* player = FindPlayer(args->client);
		if (player != nullptr)
		{
			if (base != nullptr)
			{
				base->remove_client(args->client);
			}
			player->set_base(0);
		}
		break;
	}

	case CONTROLLER_MSG_BEST_PATH:
	{
		const BestPathMessage* request = static_cast<const BestPathMessage*>(data);
		if (request->fromSystem == request->toSystem)
		{
			SendSystemPath(request);
		}
		else
		{
			SendGatePath(request);
		}
		break;
	}

	case CONTROLLER_MSG_PLAYER_STATS:
	{
		const unsigned int client = *static_cast<const unsigned int*>(data);
		MPlayer* player = FindPlayer(client);
		if (player != nullptr)
		{
			SendPlayerStats(client, player);
		}
		break;
	}

	case CONTROLLER_MSG_LOCATION_EXIT:
		FindPlayer(static_cast<const ControllerArgs*>(data)->client)->set_location(0);
		break;

	case CONTROLLER_MSG_LOCATION_ENTER:
	{
		const ControllerArgs* args = static_cast<const ControllerArgs*>(data);
		FindPlayer(args->client)->set_location(args->id);
		break;
	}

	case CONTROLLER_MSG_PLAYER_CHANGED:
		FindPlayer(*static_cast<const unsigned int*>(data))->update_rank();
		break;

	case CONTROLLER_MSG_WRITE_SAVE:
	{
		const WriteSaveMessage* save = static_cast<const WriteSaveMessage*>(data);
		FindPlayer(save->client)->save(save->file);
		break;
	}

	case CONTROLLER_MSG_CHARACTER_LOADED:
		load_player(static_cast<const CharacterLoadedMessage*>(data));
		break;

	case CONTROLLER_MSG_LOGOUT:
		RemovePlayer(*static_cast<const unsigned int*>(data));
		break;

	case CONTROLLER_MSG_LOAD_GAME:
	{
		INI_Reader& ini = *const_cast<INI_Reader*>(static_cast<const INI_Reader*>(data));
		LoadBaseInfos(ini);
		ini.reset();
		LoadLockedGates(ini);
		ini.reset();
		LoadSystemData(ini);
		ini.reset();
		InitSystemPaths();
		break;
	}

	case CONTROLLER_MSG_SAVE_GAME:
	{
		FILE* file = const_cast<FILE*>(static_cast<const FILE*>(data));
		SaveBaseInfos(file);
		SaveLockedGates(file);
		SaveSystemData(file);
		break;
	}
	}
}

// A player's mission record is made anew from his saved game.
void GameSupport::load_player(const CharacterLoadedMessage* message)
{
	RemovePlayer(message->client);

	MPlayer* player = new MPlayer(message->client);
	g_players[message->client] = player;
	message->ini->reset();
	player->load(*message->ini);
}
