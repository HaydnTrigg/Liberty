#include <string.h>

#include "MissionBases.h"
#include "PlayerClasses.h"

/*
 * Player.cpp
 *
 * MPlayer: the mission side of a player - where he is, what he may dock
 * with and fly through, his mission and its group, the base NPCs he met and
 * what he learnt from them, and the "mPlayer" section of his save game.
 */

namespace
{
	// The story states that end a mission of the story: reached in order,
	// each raises the player's rank by one.
	bool IsRankState(int state)
	{
		switch (state)
		{
		case 3:
		case 5:
		case 7:
		case 9:
		case 10:
		case 12:
		case 13:
		case 15:
		case 16:
		case 18:
		case 19:
		case 22:
		case 24:
		case 25:
		case 27:
		case 28:
		case 31:
		case STORY_STATE_END:
			return true;
		default:
			return false;
		}
	}

	// The clients of a player's group.
	std::vector<unsigned int> GetGroupMembers(unsigned int client)
	{
		std::vector<unsigned int> members;
		pub::Player::GetGroupMembers(client, members);
		return members;
	}

	// Whether 'ring' is 'first' or 'last' of a lane or lies between them.
	bool IsBetweenRings(const std::vector<TradeLaneRing>& lane, unsigned int first, unsigned int last, unsigned int ring)
	{
		if (ring == first || ring == last)
		{
			return true;
		}

		bool inside = false;
		for (const TradeLaneRing& it : lane)
		{
			if (it.ring == first || it.ring == last)
			{
				inside = !inside;
			}
			if (it.ring == ring && inside)
			{
				return true;
			}
		}
		return false;
	}
}

MPlayer::MPlayer(const unsigned int& client) : RepInstance(&client), client(client), ship(nullptr), location(0),
	system(nullptr), base(nullptr), ship_destroyed(false), can_dock(true), can_tl(true), flags(0), flags_timer(NO_TIME),
	mission(0), story_state(0), next_offer(1), maneuver(0), maneuver_target(0)
{
	pub::Player::GetRep(client, rep);
}

// The player is never deleted by a release: GameSupport owns him.
int MPlayer::Release()
{
	return --refCount;
}

unsigned int MPlayer::get_flags() const
{
	return flags;
}

void MPlayer::set_flags(unsigned int flags)
{
	this->flags = flags;
}

void MPlayer::set_flags_timer(float time)
{
	flags_timer = time;
}

void MPlayer::set_ship(PlayerShip* ship)
{
	delete this->ship;
	this->ship = ship;
}

unsigned int MPlayer::get_ship_id() const
{
	return ship != nullptr ? ship->id : 0;
}

unsigned int MPlayer::get_system_id() const
{
	return system != nullptr ? system->get_id() : 0;
}

SystemInfo* MPlayer::get_system() const
{
	return system;
}

void MPlayer::set_system(unsigned int system)
{
	this->system = GetSystemInfo(system);
	if (ship != nullptr)
	{
		ship->set_system(this->system);
	}
	if (!IsNullID(system))
	{
		stats.visit_system(system);
	}
}

BaseInfo* MPlayer::get_base() const
{
	return base;
}

unsigned int MPlayer::get_base_id() const
{
	return base != nullptr ? base->base : 0;
}

void MPlayer::set_base(unsigned int base)
{
	this->base = FindBaseInfo(base);
	if (!IsNullID(base))
	{
		stats.visit_base(base);
	}
}

unsigned int MPlayer::get_location() const
{
	return location;
}

void MPlayer::set_location(unsigned int location)
{
	this->location = location;
}

// The ship's position in space, or the base's.
Vector MPlayer::get_position() const
{
	Vector position(0.0f, 0.0f, 0.0f);
	if (ship != nullptr)
	{
		position = ship->get_position();
	}
	else
	{
		pub::GF::GetBasePosition(get_system_id(), get_base_id(), position);
	}
	return position;
}

void MPlayer::set_mission_state(int state, bool advance)
{
	if (advance && IsRankState(state))
	{
		int rank;
		pub::Player::GetRank(client, rank);
		pub::Player::SetRank(client, ++rank);
	}
	story_state = state;
}

// ---- Docking and trade lanes ----------------------------------------------

// The exceptions are the objects for which the opposite holds.
void MPlayer::set_dock(bool can_dock, const std::vector<unsigned int>* exceptions)
{
	this->can_dock = can_dock;
	dock_exceptions.clear();
	if (exceptions != nullptr && !exceptions->empty())
	{
		dock_exceptions = *exceptions;
	}
}

bool MPlayer::may_dock(unsigned int target) const
{
	const bool excepted = std::find(dock_exceptions.begin(), dock_exceptions.end(), target) != dock_exceptions.end();
	return can_dock != excepted;
}

// The exceptions are parts of lanes.
void MPlayer::set_trade_lanes(bool can_tl, const std::vector<TradeLaneException>* exceptions)
{
	this->can_tl = can_tl;
	tl_exceptions.clear();
	if (exceptions != nullptr && !exceptions->empty())
	{
		tl_exceptions = *exceptions;
	}
}

// 0 if the player may fly from 'ring' to 'next', 1 if not; 2 if an exception
// starts at 'ring' but 'next' lies outside it.
int MPlayer::check_trade_lane(unsigned int ring, unsigned int next) const
{
	int result = can_tl ? 0 : 1;
	if (system == nullptr || tl_exceptions.empty())
	{
		return result;
	}

	std::vector<TradeLaneRing> lane;
	system->get_trade_lane(ring, lane);
	for (const TradeLaneRing& it : lane)
	{
		for (const TradeLaneException& exception : tl_exceptions)
		{
			if (it.ring == exception.first && ring == exception.first)
			{
				if (IsBetweenRings(lane, exception.first, exception.second, next))
				{
					result = can_tl ? 1 : 0;
				}
				else
				{
					result = 2;
				}
			}
		}
	}
	return result;
}

// ---- Money and group ------------------------------------------------------

void MPlayer::adjust_cash(int amount)
{
	pub::Player::AdjustCash(client, amount);
}

void MPlayer::reward_group(int amount)
{
	pub::Player::RewardGroup(client, amount);
}

float MPlayer::get_worth()
{
	int cash;
	pub::Player::InspectCash(client, cash);
	float assets = 0.0f;
	pub::Player::GetAssetValue(client, assets);
	return cash + assets;
}

unsigned int MPlayer::get_group_size() const
{
	unsigned int size = 1;
	pub::Player::GetGroupSize(client, size);
	return size;
}

std::wstring MPlayer::get_name() const
{
	std::wstring name;
	pub::Player::GetName(client, name);
	return name;
}

bool MPlayer::is_group_member(unsigned int client) const
{
	if (this->client == client)
	{
		return true;
	}

	bool member = false;
	pub::Player::IsGroupMember(this->client, client, member);
	return member;
}

void MPlayer::get_group_members(std::vector<unsigned int>& members) const
{
	members = GetGroupMembers(client);
}

// ---- Missions -------------------------------------------------------------

unsigned int MPlayer::get_mission() const
{
	return mission;
}

// The player's mission, or the first one of a member of his group.
unsigned int MPlayer::get_group_mission() const
{
	if (mission != 0)
	{
		return mission;
	}

	for (unsigned int member : GetGroupMembers(client))
	{
		MPlayer* player = FindPlayer(member);
		if (player != nullptr && player->mission != 0)
		{
			return player->mission;
		}
	}
	return 0;
}

// The player starts a mission that 'npc' of 'base' gave him (that meeting's
// state becomes MISSION_RUNNING); every member of his group gets the mission, with this
// player as its owner.
void MPlayer::start_mission(unsigned int mission, unsigned int base, const ID_String* npc, bool flag, unsigned int save_strid)
{
	if (base != 0 && !npc->IsEmpty())
	{
		// (The shipped code wrote the state behind the last meeting when
		// the player had not met the NPC; BUGS.md.)
		std::vector<VisitedNpc>::iterator meeting = find_meeting(base, npc->get_id());
		if (meeting != vnpcs.end())
		{
			meeting->state = MISSION_RUNNING;
		}
	}

	for (unsigned int member : GetGroupMembers(client))
	{
		MPlayer* player = FindPlayer(member);
		if (player != nullptr)
		{
			player->set_mission(mission, client, flag, save_strid);
		}
	}
}

// The player's mission ended ('result', a MissionResult: the state of the
// meeting that gave it); the mission is cleared for the whole group or for this player only.
void MPlayer::end_mission(unsigned int mission, int result, bool group)
{
	for (VisitedNpc& npc : vnpcs)
	{
		if (npc.state == MISSION_RUNNING)
		{
			npc.state = result;
		}
	}

	if (!group)
	{
		set_mission(0, 0, false, 0);
		return;
	}

	for (unsigned int member : GetGroupMembers(client))
	{
		MPlayer* player = FindPlayer(member);
		if (player != nullptr)
		{
			player->set_mission(0, 0, false, 0);
		}
	}
}

// Every controller hears of the player's mission, then Server.dll (no
// owner: the player himself).
void MPlayer::set_mission(const unsigned int& id, unsigned int owner, bool flag, unsigned int save_strid)
{
	mission = id;

	ControllerArgs args;
	args.id = mission;
	args.client = client;
	SendContentMessage(ALL_OBJECTS, CONTENT_MSG_MISSION_STARTED, &args);
	pub::Player::SetMsnID(client, mission, owner != 0 ? owner : client, flag, save_strid);
}

int MPlayer::get_maneuver() const
{
	return maneuver;
}

void MPlayer::set_maneuver(int value)
{
	maneuver = value;
}

int MPlayer::get_maneuver_target() const
{
	return maneuver_target;
}

void MPlayer::set_maneuver_target(int value)
{
	maneuver_target = value;
}

// The number of the player's next mission offer.
int MPlayer::next_offer_id()
{
	return next_offer++;
}

// ---- Base NPCs and knowledge ----------------------------------------------

int MPlayer::get_meeting_count(unsigned int base, unsigned int npc)
{
	std::vector<VisitedNpc>::iterator it = find_meeting(base, npc);
	return it != vnpcs.end() ? it->count : 0;
}

bool MPlayer::get_vnpc_state(unsigned int base, const ID_String& npc, int& state) const
{
	for (const VisitedNpc& it : vnpcs)
	{
		if (it.first == base && it.second == npc.get_id())
		{
			state = it.state;
			return true;
		}
	}
	return false;
}

// The player talks to 'npc' of 'base': the first meeting is added, a later
// one counted (the state of a finished mission goes back to 0).
void MPlayer::meet(unsigned int base, ID_String npc)
{
	if (npc.get_id() == 0)
	{
		return;
	}

	std::vector<VisitedNpc>::iterator it = find_meeting(base, npc.get_id());
	if (it == vnpcs.end() || it->count == 0)
	{
		vnpcs.push_back(VisitedNpc(base, npc.get_id(), 1, 0));
		return;
	}

	if (it->state != MISSION_RUNNING)
	{
		it->state = 0;
	}
	it->count++;
}

// How often the player learnt 'id' (0: never).
unsigned int MPlayer::get_known(unsigned int id) const
{
	for (const PlayerKnowledge& it : known)
	{
		if (it.first == id)
		{
			return it.second;
		}
	}
	return 0;
}

// The player learns 'id' (a "know" offer, a rumor).
void MPlayer::learn(unsigned int knowledge)
{
	for (PlayerKnowledge& it : known)
	{
		if (it.first == knowledge)
		{
			it.second++;
			return;
		}
	}
	known.push_back(PlayerKnowledge(knowledge, 1));
}

// ---- Save game ------------------------------------------------------------

// The "mPlayer" section of the save game.
void MPlayer::save(FILE* file)
{
	VectorSet<unsigned int> gates;
	GetLockedGates(client, gates);

	fprintf(file, "[%s]\n", "mPlayer");
	for (unsigned int gate : gates)
	{
		fprintf(file, "%s = %u\n", "locked_gate", gate);
	}

	for (const VisitedNpc& npc : vnpcs)
	{
		char base_name[64];
		pub::GetBaseNickname(base_name, sizeof(base_name), npc.first);

		ID_String nickname;
		nickname.id = npc.second;
		fprintf(file, "%s = %u, %u, %u, %u ; %s, %s\n", "vnpc", npc.first, nickname.get_id(), npc.count, npc.state,
			base_name, nickname.get_string());
	}

	for (const PlayerKnowledge& rumor : known)
	{
		fprintf(file, "%s = %u, %u\n", "rumor", rumor.first, rumor.second);
	}

	fprintf(file, "%s = %d\n", "can_dock", can_dock ? 1 : 0);
	for (unsigned int dock : dock_exceptions)
	{
		fprintf(file, "%s = %u\n", "dock_exception", dock);
	}

	fprintf(file, "%s = %d\n", "can_tl", can_tl ? 1 : 0);
	for (const TradeLaneException& lane : tl_exceptions)
	{
		fprintf(file, "%s = %u, %u\n", "tlr_exception", lane.first, lane.second);
	}

	stats.save(file);
}

// The "mPlayer" section and the player's random mission ([RandomMission]
// "type") of the save game; the reader is left where it was.
void MPlayer::load(INI_Reader& ini)
{
	vnpcs.clear();
	known.clear();

	INI_Reader::State state;
	ini.get_state(state);
	while (ini.read_header())
	{
		if (ini.is_header("mPlayer"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("locked_gate"))
				{
					LockGate(client, ini.get_value_int(0));
				}
				else if (ini.is_value("vnpc"))
				{
					vnpcs.push_back(VisitedNpc(ini.get_value_int(0), ini.get_value_int(1), ini.get_value_int(2),
						ini.get_value_int(3)));
				}
				else if (ini.is_value("can_dock"))
				{
					can_dock = ini.get_value_bool(0);
				}
				else if (ini.is_value("dock_exception"))
				{
					dock_exceptions.push_back(ini.get_value_int(0));
				}
				else if (ini.is_value("can_tl"))
				{
					can_tl = ini.get_value_bool(0);
				}
				else if (ini.is_value("tlr_exception"))
				{
					tl_exceptions.push_back(TradeLaneException(ini.get_value_int(0), ini.get_value_int(1)));
				}
				else if (ini.is_value("rumor"))
				{
					known.push_back(PlayerKnowledge(ini.get_value_int(0), ini.get_value_int(1)));
				}
				else
				{
					stats.read_value(ini);
				}
			}
		}
		else if (ini.is_header("RandomMission") && ini.read_value())
		{
			load_mission(ini);
		}
	}

	update_rank();
	ini.set_state(state);
}

// The values of a [RandomMission] section from its first one on: each "type"
// creates the player's random mission again from the values behind it.
void MPlayer::load_mission(INI_Reader& ini)
{
	do
	{
		if (!ini.is_value("type"))
		{
			continue;
		}

		char name[60];
		strncpy(name, ini.get_value_string(0), sizeof(name));

		MissionCreateInfo info;
		CreateMissionCreator(name, info);
		const pub::Controller::CreateParms* parms;
		if (info.mission->load(ini, parms, client))
		{
			mission = pub::Controller::Create("content.dll", name, parms, pub::Controller::PRIORITY_ABOVE_NORMAL);

			ControllerArgs args;
			args.id = mission;
			args.client = client;
			SendContentMessage(ALL_OBJECTS, CONTENT_MSG_MISSION_STARTED, &args);
			pub::Player::SetMsnID(client, mission, client, false, 0);
		}
		info.mission->Release();
	}
	while (ini.read_value());
}
