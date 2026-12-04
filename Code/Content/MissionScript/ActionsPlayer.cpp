#include <string.h>

#include <list>
#include <vector>

#include <Common/AIOps.h>
#include <Common/BehaviorTypes.h>

#include "MissionScript/MissionScript.h"

/*
 * ActionsPlayer.cpp
 *
 * The actions of the story missions on the player: his cash, cargo, ship
 * and loadout, where his ship is and may go (docks, trade lanes, jump
 * gates), what it does (maneuvers, docking, idling, formations), the
 * enemies it may have, and the camera.
 */

namespace
{
	// What Act_RemoveCargo hands pub::Player::EnumerateCargo: the id of the
	// first item of cargo of the good.
	struct CargoItemFinder : public pub::CargoEnumerator
	{
		CargoItemFinder(unsigned int good) : good(good), found(false), id(SUBOBJ_ID_NONE)
		{
		}

		void cargo(const unsigned int& item_good, int count, unsigned short item_id) override
		{
			if (item_good == good && !found)
			{
				id = item_id;
				found = true;
			}
		}

		unsigned int good;
		bool found;
		unsigned short id;
	};
}

// ---- Cash, cargo, ship ----------------------------------------------------

Act_AdjAcct::Act_AdjAcct(MissionBase* mission) : TriggerAction(mission), amount(0)
{
}

void Act_AdjAcct::read(INI_Reader& ini)
{
	amount = ini.get_value_int(0);
}

bool Act_AdjAcct::execute()
{
	if (FindPlayer(mission->owner_client) != nullptr)
	{
		mission->owner_player->adjust_cash(amount);
	}
	return true;
}

Act_RemoveCargo::Act_RemoveCargo(MissionBase* mission) : TriggerAction(mission), count(1)
{
}

// "loot [, count]": the [MsnLoot] whose good is taken.
void Act_RemoveCargo::read(INI_Reader& ini)
{
	cargo = ini.get_value_string(0);
	if (!ini.is_value_empty(1))
	{
		count = ini.get_value_int(1);
	}
}

// The loot's good leaves the player's cargo.
bool Act_RemoveCargo::execute()
{
	MissionLoot* loot = mission->find_loot(mission->find_loot_id(cargo));
	if (loot == nullptr)
	{
		return true;
	}

	unsigned int good = 0;
	pub::TranslateArchToGood(loot->loot.archID, good);

	CargoItemFinder finder(good);
	pub::Player::EnumerateCargo(mission->owner_client, finder);
	if (!IsNullID(finder.id))
	{
		pub::Player::RemoveCargo(mission->owner_client, finder.id, count);
	}
	return true;
}

Act_SetShipAndLoadout::Act_SetShipAndLoadout(MissionBase* mission) : TriggerAction(mission), ship(0)
{
}

// "ship / none, loadout / none"
void Act_SetShipAndLoadout::read(INI_Reader& ini)
{
	if (!ini.is_value_empty(0))
	{
		ship_name = ini.get_value_string(0);
		if (_stricmp(ini.get_value_string(0), "none"))
		{
			pub::GetShipID(ship, ini.get_value_string(0));
		}
	}

	if (!ini.is_value_empty(1))
	{
		loadout_name = ini.get_value_string(1);
		if (_stricmp(ini.get_value_string(1), "none"))
		{
			unsigned int id = 0;
			if (pub::GetLoadoutID(id, ini.get_value_string(1)) == 0)
			{
				pub::GetLoadout(loadout, id);
			}
		}
	}
}

bool Act_SetShipAndLoadout::execute()
{
	pub::Player::SetShipAndLoadout(mission->owner_client, ship, loadout);
	return true;
}

// ---- Where the player's ship is -------------------------------------------

Act_MovePlayer::Act_MovePlayer(MissionBase* mission) : TriggerAction(mission)
{
}

// "x, y, z, range"
void Act_MovePlayer::read(INI_Reader& ini)
{
	position.x = ini.get_value_float(0);
	position.y = ini.get_value_float(1);
	position.z = ini.get_value_float(2);
	range = ini.get_value_float(3) * ini.get_value_float(3);
}

bool Act_MovePlayer::execute()
{
	mission->move_player(position, range);
	return true;
}

Act_SetOrient::Act_SetOrient(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_SetOrient::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	orientation.w = ini.get_value_float(1);
	orientation.x = ini.get_value_float(2);
	orientation.y = ini.get_value_float(3);
	orientation.z = ini.get_value_float(4);
}

// The object turns where it is (in the player's system); false: no such
// object.
bool Act_SetOrient::execute()
{
	unsigned int id = mission->find_object_id(object);
	if (IsNullID(id))
	{
		return false;
	}

	Vector position;
	Matrix current;
	pub::SpaceObj::GetLocation(id, position, current);

	if (FindPlayer(mission->owner_client) != nullptr)
	{
		SystemInfo* system = mission->owner_player->get_system();
		if (system != nullptr)
		{
			RelocateShip(id, system->get_id(), position, Matrix(orientation));
		}
	}
	return true;
}

Act_SetInitialPlayerPos::Act_SetInitialPlayerPos(MissionBase* mission) : TriggerAction(mission)
{
}

// "x, y, z, w, x, y, z" (the quaternion is not normalized).
void Act_SetInitialPlayerPos::read(INI_Reader& ini)
{
	transform.set_position(Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2)));
	transform.set_orientation(Quaternion(ini.get_value_float(3), ini.get_value_float(4), ini.get_value_float(5),
		ini.get_value_float(6)));
}

bool Act_SetInitialPlayerPos::execute()
{
	if (pub::Player::SetInitialPos(mission->owner_client, transform.get_position()) == 0)
	{
		pub::Player::SetInitialOrnt(mission->owner_client, transform.get_orientation());
	}
	return true;
}

// ---- Where the player's ship may go ---------------------------------------

Act_ForceLand::Act_ForceLand(MissionBase* mission) : TriggerAction(mission), base(0)
{
}

void Act_ForceLand::read(INI_Reader& ini)
{
	// The base's nickname is cut to 31 characters.
	TString<32> name(ini.get_value_string(0));
	pub::GetBaseID(base, name.data);
}

bool Act_ForceLand::execute()
{
	pub::Player::ForceLand(mission->owner_client, base);
	return true;
}

Act_DockRequest::Act_DockRequest(MissionBase* mission) : TriggerAction(mission), target(0)
{
}

void Act_DockRequest::read(INI_Reader& ini)
{
	target = pub::GetNicknameId(ini.get_value_string(0));
}

// The first player's ship asks to dock (not while docked); false: there is
// no player.
bool Act_DockRequest::execute()
{
	MPlayer* player = GetFirstPlayer();
	if (player == nullptr)
	{
		return false;
	}

	unsigned int ship = player->get_ship_id();
	if (ship != 0)
	{
		pub::SpaceObj::DockRequest(ship, target);
	}
	return true;
}

Act_LockDock::Act_LockDock(MissionBase* mission) : TriggerAction(mission), object(""), gate(""), lock(-1)
{
}

// "Player / Everyone, gate, lock / unlock" (any other third value: nothing).
void Act_LockDock::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	gate = ini.get_value_string(1);

	if (!_stricmp(ini.get_value_string(2), "lock"))
	{
		lock = 1;
	}
	else if (!_stricmp(ini.get_value_string(2), "unlock"))
	{
		lock = 0;
	}
}

// "Player": the gate is locked for the player, or unlocked for him and for
// every player; "Everyone": for the NPCs as well.
bool Act_LockDock::execute()
{
	unsigned int id = pub::GetNicknameId(gate.data);
	unsigned int client = mission->owner_client;

	if (!strcmp(object.data, PLAYER_NICKNAME))
	{
		if (lock == 1)
		{
			LockGate(client, id);
		}
		else if (lock == 0)
		{
			UnlockGate(client, id);
			UnlockGate(ALL_OBJECTS, id);
		}
	}
	else if (!strcmp(object.data, "Everyone"))
	{
		if (lock == 1)
		{
			LockGate(client, id);
			LockGateForNpcs(id);
		}
		else if (lock == 0)
		{
			UnlockGateForNpcs(id);
			UnlockGate(client, id);
			UnlockGate(ALL_OBJECTS, id);
		}
	}
	return true;
}

Act_PlayerCanDock::Act_PlayerCanDock(MissionBase* mission) : TriggerAction(mission)
{
}

// "yes / no [, object ...]": the objects the player may dock with all the
// same.
void Act_PlayerCanDock::read(INI_Reader& ini)
{
	can_dock = ini.get_value_bool(0);

	for (unsigned int i = 1; !ini.is_value_empty(i); i++)
	{
		exceptions.push_back(pub::GetNicknameId(ini.get_value_string(i)));
	}
}

bool Act_PlayerCanDock::execute()
{
	if (FindPlayer(mission->owner_client) != nullptr)
	{
		mission->owner_player->set_dock(can_dock, &exceptions);
	}
	return true;
}

Act_PlayerCanTradelane::Act_PlayerCanTradelane(MissionBase* mission) : TriggerAction(mission), can_tl(true)
{
}

// "yes / no [, ring, ring ...]": the pairs of rings the player may fly
// between all the same.
void Act_PlayerCanTradelane::read(INI_Reader& ini)
{
	can_tl = ini.get_value_bool(0);

	for (unsigned int i = 1; !ini.is_value_empty(i); i += 2)
	{
		TradeLaneException lane;
		lane.first = pub::GetNicknameId(ini.get_value_string(i));
		lane.second = pub::GetNicknameId(ini.get_value_string(i + 1));
		exceptions.push_back(lane);
	}
}

bool Act_PlayerCanTradelane::execute()
{
	if (FindPlayer(mission->owner_client) != nullptr)
	{
		mission->owner_player->set_trade_lanes(can_tl, &exceptions);
	}
	return true;
}

// ---- What the player's ship does ------------------------------------------

Act_EnableManeuver::Act_EnableManeuver(MissionBase* mission) : TriggerAction(mission), maneuver(-1), enable(true)
{
}

void Act_EnableManeuver::read(INI_Reader& ini)
{
	maneuver = BehaviorTypes::get_behavior_id(ini.get_value_string(0));
	enable = ini.get_value_bool(1);
}

bool Act_EnableManeuver::execute()
{
	return pub::AI::enable_maneuver(mission->owner_player->get_ship_id(), maneuver, enable);
}

Act_LockManeuvers::Act_LockManeuvers(MissionBase* mission) : TriggerAction(mission), lock(false)
{
}

void Act_LockManeuvers::read(INI_Reader& ini)
{
	lock = ini.get_value_bool(0);
}

bool Act_LockManeuvers::execute()
{
	return pub::AI::lock_maneuvers(mission->owner_player->get_ship_id(), lock);
}

Act_PobjIdle::Act_PobjIdle(MissionBase* mission) : TriggerAction(mission)
{
}

// The player's ship idles (not while docked).
bool Act_PobjIdle::execute()
{
	if (FindPlayer(mission->owner_client) != nullptr && mission->owner_player->get_ship_id() != 0)
	{
		pub::AI::DirectiveIdleOp idle;
		pub::AI::SubmitDirective(mission->owner_player->get_ship_id(), &idle);
	}
	return true;
}

Act_PlayerForm::Act_PlayerForm(MissionBase* mission) : TriggerAction(mission), ship("")
{
}

// "formation, ship"
void Act_PlayerForm::read(INI_Reader& ini)
{
	formation = FindFormation(CreateID(ini.get_value_string(0)));
	ship = ini.get_value_string(1);
}

// The player's ship and the NPC ship form up.
bool Act_PlayerForm::execute()
{
	if (FindPlayer(mission->owner_client) != nullptr)
	{
		std::list<NpcDirectives*> ships;
		ships.push_back(mission->owner_player->get_ship());
		ships.push_back(mission->find_ship(ship));
		FormShips(ships, formation, false);
	}
	return true;
}

Act_PlayerEnemyClamp::Act_PlayerEnemyClamp(MissionBase* mission) : TriggerAction(mission), min_enemies(2), max_enemies(2)
{
}

void Act_PlayerEnemyClamp::read(INI_Reader& ini)
{
	min_enemies = ini.get_value_int(0);
	max_enemies = ini.get_value_int(1);
}

bool Act_PlayerEnemyClamp::execute()
{
	if (FindPlayer(mission->owner_client) != nullptr && !IsNullID(mission->owner_player->get_ship_id()))
	{
		pub::AI::set_player_enemy_clamp(mission->owner_player->ship->get_id(), min_enemies, max_enemies);
	}
	return true;
}

// ---- The camera -----------------------------------------------------------

Act_StaticCam::Act_StaticCam(MissionBase* mission) : TriggerAction(mission), unknown3C(0.0f), unknown40(0.0f)
{
}

// "x, y, z, w, x, y, z [, a, b]" (the two numbers for pub::Player::
// SetCamera).
void Act_StaticCam::read(INI_Reader& ini)
{
	transform.translation.x = ini.get_value_float(0);
	transform.translation.y = ini.get_value_float(1);
	transform.translation.z = ini.get_value_float(2);

	Quaternion q(ini.get_value_float(3), ini.get_value_float(4), ini.get_value_float(5), ini.get_value_float(6));
	q.normalize();
	transform.set_orientation(q);

	if (!ini.is_value_empty(7))
	{
		unknown3C = ini.get_value_float(7);
	}
	if (!ini.is_value_empty(8))
	{
		unknown40 = ini.get_value_float(8);
	}
}

// The player's camera is held; the player is invulnerable, the nags, the
// mission's NPC ships and the comms are quiet.
bool Act_StaticCam::execute()
{
	if (pub::Player::SetCamera(mission->owner_client, transform, unknown3C, unknown40) == 0)
	{
		mission->hold_player();
	}
	return true;
}

Act_RevertCam::Act_RevertCam(MissionBase* mission) : TriggerAction(mission)
{
}

bool Act_RevertCam::execute()
{
	if (pub::Player::RevertCamera(mission->owner_client) == 0)
	{
		mission->release_player();
	}
	return true;
}
