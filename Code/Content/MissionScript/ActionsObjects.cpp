#include <math.h>
#include <string.h>

#include <map>
#include <vector>

#include "MissionScript/MissionScript.h"

/*
 * ActionsObjects.cpp
 *
 * The actions of the story missions on the objects of space: the mission's
 * ships, wings, solars and loot are spawned (at their [Msn*] places or at
 * the action's), moved, destroyed, labelled and marked; their health,
 * cloaks, fuses, invulnerability, life time, flight, meta behaviours,
 * directives and pilot parameters are set; the objects of a label follow
 * the player through the jump gates; a space script is called.
 */

namespace
{
	// The pilot parameters of Act_PilotParams by name.
	struct PilotParamName
	{
		const char* name;
		int mode;
	};

	const PilotParamName PILOT_PARAM_NAMES[] =
	{
		{ "no_flee", 0 },
		{ "normal_flee", 1 },
	};

	// The value of "no objectives" of Act_SpawnShip / Act_SpawnShipRel.
	const char NO_OBJECTIVES[] = "no_ol";

	// The orientation of a transform: the quaternion "w, x, y, z" from value
	// 'index' on, normalized. False: none.
	bool ReadOrientation(INI_Reader& ini, unsigned int index, Transform& transform)
	{
		if (ini.is_value_empty(index))
		{
			return false;
		}

		Quaternion q(ini.get_value_float(index), ini.get_value_float(index + 1), ini.get_value_float(index + 2),
			ini.get_value_float(index + 3));
		q.normalize();
		transform.set_orientation(q);
		return true;
	}

	// The position and the orientation of a transform: "x, y, z [, w, x, y,
	// z]" from value 'index' on. False: no position.
	bool ReadPlacement(INI_Reader& ini, unsigned int index, Transform& transform, bool& has_orientation)
	{
		if (ini.is_value_empty(index))
		{
			return false;
		}

		transform.translation.set(ini.get_value_float(index), ini.get_value_float(index + 1),
			ini.get_value_float(index + 2));
		if (ReadOrientation(ini, index + 3, transform))
		{
			has_orientation = true;
		}
		return true;
	}

	// The name of a mission object, or "".
	TString<48> GetMissionObjectName(Mission* mission, unsigned int object)
	{
		NpcShip* ship = mission->find_ship(object);
		if (ship != nullptr)
		{
			return ship->nickname;
		}

		MissionSolar* solar = mission->find_solar(object);
		if (solar != nullptr)
		{
			return solar->name;
		}

		MissionLoot* loot = mission->find_loot(object);
		if (loot != nullptr)
		{
			return loot->name;
		}
		return TString<48>();
	}
}

// ---- Health, cloaks, fuses, destruction -------------------------------------

Act_AdjHealth::Act_AdjHealth(MissionBase* mission) : TriggerAction(mission), amount(0.0f)
{
}

void Act_AdjHealth::read(INI_Reader& ini)
{
	label.id = CreateID(ini.get_value_string(0));
	amount = ini.get_value_float(1);
}

// The healths are all worked out before any is set.
bool Act_AdjHealth::execute()
{
	std::map<unsigned int, float> healths;

	for (std::multimap<unsigned int, unsigned int>::iterator it = mission->label_objects.lower_bound(label.id);
		it != mission->label_objects.upper_bound(label.id); ++it)
	{
		float health = 0.0f;
		pub::SpaceObj::GetRelativeHealth(it->second, health);
		health += amount;
		if (health < 0.0f)
		{
			health = 0.0f;
		}
		else if (health > 1.0f)
		{
			health = 1.0f;
		}
		healths.insert(std::map<unsigned int, float>::value_type(it->second, health));
	}

	for (const std::pair<const unsigned int, float>& health : healths)
	{
		pub::SpaceObj::SetRelativeHealth(health.first, health.second);
	}
	return true;
}

Act_Cloak::Act_Cloak(MissionBase* mission) : TriggerAction(mission), cloak(false)
{
}

void Act_Cloak::read(INI_Reader& ini)
{
	label = ini.get_value_string(0);
	cloak = ini.get_value_bool(1);
}

// The cloaks of the label's objects; the mission's decloaked list
// (Mission::decloaked_objects) follows them.
bool Act_Cloak::execute()
{
	unsigned int id = CreateID(label);

	for (std::multimap<unsigned int, unsigned int>::iterator it = mission->label_objects.lower_bound(id);
		it != mission->label_objects.upper_bound(id); ++it)
	{
		TString<48> name = mission->get_object_name(it->second);

		std::list<TString<48>>::iterator decloaked = mission->decloaked_objects.begin();
		while (decloaked != mission->decloaked_objects.end() && !(*decloaked == name.data))
		{
			++decloaked;
		}
		bool found = decloaked != mission->decloaked_objects.end();

		if (cloak)
		{
			if (found)
			{
				mission->decloaked_objects.erase(decloaked);
			}
		}
		else if (!found)
		{
			mission->decloaked_objects.push_back(name);
		}

		// The cloak is the first equipment of its class.
		pub::SpaceObj::EQInfo info = {};
		info.type = 2;
		info.activate = cloak;
		pub::SpaceObj::ActivateEquipment(it->second, &info);
	}
	return true;
}

Act_LightFuse::Act_LightFuse(MissionBase* mission) : TriggerAction(mission), fuse(""), object(""), delay(0.0f)
{
}

void Act_LightFuse::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	fuse = ini.get_value_string(1);
	if (!ini.is_value_empty(2))
	{
		delay = ini.get_value_float(2);
	}
}

// False: no such object.
bool Act_LightFuse::execute()
{
	unsigned int id = mission->find_object_id(object);
	if (IsNullID(id))
	{
		return false;
	}

	pub::SpaceObj::LightFuse(id, fuse, delay);
	return true;
}

Act_Destroy::Act_Destroy(MissionBase* mission) : TriggerAction(mission), object(""), type(FUSE)
{
}

void Act_Destroy::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	if (!ini.is_value_empty(1))
	{
		if (!_stricmp(ini.get_value_string(1), "EXPLODE"))
		{
			type = FUSE;
		}
		else if (!_stricmp(ini.get_value_string(1), "SILENT"))
		{
			type = VANISH;
		}
	}
}

bool Act_Destroy::execute()
{
	unsigned int id = mission->find_object_id(object);
	if (!IsNullID(id))
	{
		pub::SpaceObj::Destroy(id, type);
	}
	return true;
}

Act_DisableTradelane::Act_DisableTradelane(MissionBase* mission) : TriggerAction(mission), ring(0)
{
}

void Act_DisableTradelane::read(INI_Reader& ini)
{
	ring = pub::GetNicknameId(ini.get_value_string(0));
}

// The ring's shields are drained.
bool Act_DisableTradelane::execute()
{
	pub::SpaceObj::DrainShields(ring);
	return true;
}

Act_Invulnerable::Act_Invulnerable(MissionBase* mission) : TriggerAction(mission), invulnerable(false),
	allow_player_damage(false), max_hp_loss(0.0f)
{
}

void Act_Invulnerable::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	invulnerable = ini.get_value_bool(1);
	if (!ini.is_value_empty(2))
	{
		allow_player_damage = ini.get_value_bool(2);
	}
	if (!ini.is_value_empty(3))
	{
		max_hp_loss = ini.get_value_float(3);
	}
}

// The player's ship, the objects of a label (the mission's [Invulnerables]
// list, Mission::invulnerables, follows them) or an object of the player's
// system by its name.
bool Act_Invulnerable::execute()
{
	static const unsigned int ID_PLAYER = CreateID(PLAYER_NICKNAME);

	unsigned int id = CreateID(object);
	if (id == ID_PLAYER)
	{
		if (FindPlayer(mission->owner_client) != nullptr)
		{
			pub::SpaceObj::SetInvincible(mission->owner_player->get_ship_id(), invulnerable, allow_player_damage,
				max_hp_loss);
		}
		return true;
	}

	std::multimap<unsigned int, unsigned int>::iterator it = mission->label_objects.lower_bound(id);
	if (it != mission->label_objects.upper_bound(id))
	{
		for (; it != mission->label_objects.upper_bound(id); ++it)
		{
			pub::SpaceObj::SetInvincible(it->second, invulnerable, allow_player_damage, max_hp_loss);

			TString<48> name = mission->get_object_name(it->second);
			std::list<MissionInvulnerable>::iterator entry = mission->invulnerables.begin();
			while (entry != mission->invulnerables.end() && !(entry->name == name.data))
			{
				++entry;
			}

			if (invulnerable)
			{
				if (entry == mission->invulnerables.end())
				{
					mission->invulnerables.push_back(MissionInvulnerable(name, max_hp_loss, allow_player_damage));
				}
			}
			else if (entry != mission->invulnerables.end())
			{
				mission->invulnerables.erase(entry);
			}
		}
	}
	else if (FindPlayer(mission->owner_client) != nullptr)
	{
		SystemInfo* system = mission->owner_player->get_system();
		if (system != nullptr)
		{
			unsigned int object_id = system->find_object_id(object, mission->id);
			if (!IsNullID(object_id))
			{
				pub::SpaceObj::SetInvincible(object_id, invulnerable, allow_player_damage, max_hp_loss);
			}
		}
	}
	return true;
}

// ---- Labels and marks -----------------------------------------------------

Act_Jumper::Act_Jumper(MissionBase* mission) : TriggerAction(mission), jumper(false)
{
}

void Act_Jumper::read(INI_Reader& ini)
{
	label.id = CreateID(ini.get_value_string(0));
	jumper = ini.get_value_bool(1);
}

// The mission's ships of the label (their [MsnShip] records) follow the
// player through jump gates or not; a jumper becomes an object the mission
// owns.
bool Act_Jumper::execute()
{
	for (std::map<unsigned int, NpcShip*>::iterator it = mission->npc_ships.begin(); it != mission->npc_ships.end(); ++it)
	{
		NpcShip* npc = it->second;
		if (!npc->has_label(label.id))
		{
			continue;
		}

		MissionShip* ship = mission->find_msn_ship(npc->nickname);
		if (ship == nullptr)
		{
			continue;
		}

		ship->jumper = jumper;
		if (jumper)
		{
			if (mission->find_owned_ship(npc->nickname) == nullptr)
			{
				mission->jumpers.push_back(MissionOwnedObject(npc));
			}
		}
		else
		{
			mission->remove_owned_ship(npc->get_id());
		}
	}
	return true;
}

Act_MarkObj::Act_MarkObj(MissionBase* mission) : TriggerAction(mission), name(""), mark(0)
{
}

void Act_MarkObj::read(INI_Reader& ini)
{
	name = ini.get_value_string(0);
	mark = ini.get_value_int(1);
}

// Marks the objects of a label (Mission::label_objects: label -> object), else
// the object of the name. False: an object is not there.
bool Act_MarkObj::execute()
{
	bool result = true;
	unsigned int label = CreateID(name.data);

	std::multimap<unsigned int, unsigned int>::iterator it = mission->label_objects.lower_bound(label);
	if (it != mission->label_objects.upper_bound(label))
	{
		for (; it != mission->label_objects.upper_bound(label); ++it)
		{
			if (!IsNullID(it->second))
			{
				mission->mark_obj(it->second, mark, GetMissionObjectName(mission, it->second));
			}
			else
			{
				result = false;
			}
		}
	}
	else
	{
		// (The shipped code tests the value of the map's end, not the object
		// found.)
		unsigned int object = mission->find_object_id(name);
		if (!IsNullID(object))
		{
			mission->mark_obj(object, mark, name);
		}
		else
		{
			result = false;
		}
	}
	return result;
}

Act_SetPriority::Act_SetPriority(MissionBase* mission) : TriggerAction(mission), priority(0)
{
}

void Act_SetPriority::read(INI_Reader& ini)
{
	label.id = CreateID(ini.get_value_string(0));

	if (!_stricmp(ini.get_value_string(1), "NORMAL"))
	{
		priority = 1;
	}
	else if (!_stricmp(ini.get_value_string(1), "ALWAYS_EXECUTE"))
	{
		priority = 0;
	}
}

// The directive priority of the label's ships.
bool Act_SetPriority::execute()
{
	for (std::multimap<unsigned int, unsigned int>::iterator it = mission->label_objects.lower_bound(label.id);
		it != mission->label_objects.upper_bound(label.id); ++it)
	{
		NpcShip* npc = mission->find_ship(it->second);
		if (npc != nullptr)
		{
			npc->set_priority(static_cast<pub::AI::DirectivePriority>(priority));
		}
	}
	return true;
}

// ---- Spawning -------------------------------------------------------------

Act_SpawnShip::Act_SpawnShip(MissionBase* mission) : TriggerAction(mission), name(""), ship_name(""),
	has_position(false), has_orientation(false), has_name(false)
{
}

// "ship [, objectives [, x, y, z [, w, x, y, z]]]"
void Act_SpawnShip::read(INI_Reader& ini)
{
	name = ini.get_value_string(0);

	if (!ini.is_value_empty(1))
	{
		objectives.id = CreateID(ini.get_value_string(1));
		has_position = ReadPlacement(ini, 2, transform, has_orientation);
	}
}

// The ships of the mission's wing of the name, at the action's position /
// orientation if it has them; their hit points are the [MsnShip]'s.
bool Act_SpawnShip::execute()
{
	for (MissionFormation& wing : mission->formations)
	{
		if (!(name == wing.nickname.data))
		{
			continue;
		}

		MissionFormation copy = wing;
		for (MissionShip& ship : copy.ships)
		{
			ship.hit_points = ship.initial_hit_points;
		}

		if (!objectives.IsEmpty())
		{
			if (objectives.id != CreateID(NO_OBJECTIVES))
			{
				copy.ships.front().init_objectives.id = objectives.id;
			}
			if (has_position)
			{
				copy.rel_pos = false;
				copy.transform.set_position(transform.get_position());
			}
			if (has_orientation)
			{
				copy.transform.set_orientation(transform);
			}
			if (has_name)
			{
				copy.ships.front().nickname = ship_name;
			}
		}
		mission->spawn_formation(copy);
		return true;
	}
	return true;
}

Act_SpawnShipRel::Act_SpawnShipRel(MissionBase* mission) : TriggerAction(mission), unknownDC(false), has_name(false),
	angle(-1.0f)
{
}

void Act_SpawnShipRel::read(INI_Reader& ini)
{
	name = ini.get_value_string(0);
	objectives.id = CreateID(ini.get_value_string(1));
	rel_object = ini.get_value_string(2);

	const char* kind = ini.get_value_string(3);
	if (!_stricmp(kind, "DIRECTIONAL"))
	{
		mode = 1;
	}
	else if (!_stricmp(kind, "POINT"))
	{
		mode = 0;
	}
	else if (!_stricmp(kind, "RELATIVE"))
	{
		mode = 2;
	}

	transform.translation.set(ini.get_value_float(4), ini.get_value_float(5), ini.get_value_float(6));
	if (!ini.is_value_empty(7))
	{
		angle = ini.get_value_float(7);
		if (!ini.is_value_empty(8))
		{
			has_name = true;
			ship_name = ini.get_value_string(8);
		}
	}
}

// The ship of the name (or each ship of the wing of the name: the first one
// in every wing that has it), placed relative to an object.
bool Act_SpawnShipRel::execute()
{
	for (MissionFormation& wing : mission->formations)
	{
		for (MissionShip& ship : wing.ships)
		{
			if (!(name == ship.nickname.data) && !(name == wing.nickname.data))
			{
				continue;
			}

			MissionFormation copy = wing;
			copy.ships.clear();
			copy.ships.push_back(ship);

			if (!objectives.IsEmpty())
			{
				if (objectives.id != CreateID(NO_OBJECTIVES))
				{
					copy.ships.front().init_objectives.id = objectives.id;
				}

				unsigned int object = mission->find_object_id(rel_object);
				PlaceRelative(mode, object, transform, angle, copy.transform);
				if (has_name)
				{
					copy.ships.front().nickname = ship_name;
				}
			}
			mission->spawn_formation(copy);
			break;
		}
	}
	return true;
}

Act_SpawnSolar::Act_SpawnSolar(MissionBase* mission) : TriggerAction(mission), name(""), has_position(false),
	has_orientation(false)
{
}

// "solar [, x, y, z [, w, x, y, z]]"
void Act_SpawnSolar::read(INI_Reader& ini)
{
	name = ini.get_value_string(0);
	has_position = ReadPlacement(ini, 1, transform, has_orientation);
}

// The mission's solar of the name, at the action's position (with its own
// orientation unless the action has one).
bool Act_SpawnSolar::execute()
{
	for (MissionSolar& solar : mission->solars)
	{
		if (!(solar.name == name.data))
		{
			continue;
		}

		if (has_position)
		{
			// As shipped: the solar's orientation stays in the action.
			if (!has_orientation)
			{
				transform.set_orientation(solar.transform);
			}
			mission->spawn_solar(name, &transform);
		}
		else
		{
			mission->spawn_solar(name, nullptr);
		}
		break;
	}
	return true;
}

Act_SpawnFormation::Act_SpawnFormation(MissionBase* mission) : TriggerAction(mission), name(""), has_position(false),
	has_orientation(false)
{
}

// "formation [, x, y, z [, w, x, y, z]]"
void Act_SpawnFormation::read(INI_Reader& ini)
{
	name = ini.get_value_string(0);
	has_position = ReadPlacement(ini, 1, transform, has_orientation);
}

// The ships of the mission's wing of the name (at the action's position /
// orientation); their hit points are the [MsnShip]'s.
bool Act_SpawnFormation::execute()
{
	for (MissionFormation& wing : mission->formations)
	{
		if (!(name == wing.nickname.data))
		{
			continue;
		}

		for (MissionShip& ship : wing.ships)
		{
			ship.hit_points = ship.initial_hit_points;
		}

		if (has_position)
		{
			MissionFormation copy = wing;
			copy.transform.set_position(transform.get_position());
			if (has_orientation)
			{
				copy.transform.set_orientation(transform);
			}
			mission->spawn_formation(copy);
		}
		else
		{
			mission->spawn_formation(wing);
		}
		break;
	}
	return true;
}

Act_SpawnLoot::Act_SpawnLoot(MissionBase* mission) : TriggerAction(mission), has_position(false), has_orientation(false)
{
}

// "loot [, x, y, z [, w, x, y, z]]"
void Act_SpawnLoot::read(INI_Reader& ini)
{
	name = ini.get_value_string(0);
	has_position = ReadPlacement(ini, 1, transform, has_orientation);
}

// The mission's loot of the name (at the action's position / orientation).
bool Act_SpawnLoot::execute()
{
	for (MissionLoot& loot : mission->loots)
	{
		if (!(name == loot.name.data))
		{
			continue;
		}

		if (has_position)
		{
			MissionLoot copy = loot;
			copy.loot.position = transform.get_position();
			if (has_orientation)
			{
				copy.loot.orientation = transform.get_orientation();
			}
			mission->spawn_loot(copy);
		}
		else
		{
			mission->spawn_loot(loot);
		}
		break;
	}
	return true;
}

// The transform of a ship placed relative to 'object'.
void PlaceRelative(const int& mode, const unsigned int& object, const Transform& offset, float angle, Transform& result)
{
	// The distance of a ship placed towards the object (mode 0).
	const float PLACE_DISTANCE = 2500.0f;

	Vector position;
	Matrix orientation;
	pub::SpaceObj::GetLocation(object, position, orientation);

	Matrix rotation;
	rotation.set_identity();
	if (angle >= 0.0f)
	{
		rotation.set_y_rotation(angle * MUL_DEG_TO_RAD);
	}
	rotation = mul(rotation, orientation);

	switch (mode)
	{
	case 0:
	{
		Vector direction = position - offset.translation;
		direction.fast_normalize();
		result.translation = position -
			direction * static_cast<float>(sqrt(PLACE_DISTANCE * PLACE_DISTANCE / direction.magnitude_squared()));
		break;
	}

	case 1:
		result.translation = position + offset.translation;
		break;

	case 2:
		result.translation = mul(orientation, offset.translation) + position;
		break;
	}
	result.set_orientation(rotation);
}

// ---- Moving ships ---------------------------------------------------------

Act_RelocateForm::Act_RelocateForm(MissionBase* mission) : TriggerAction(mission)
{
}

// "ship, x, y, z [, w, x, y, z]"
void Act_RelocateForm::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);
	transform.translation.set(ini.get_value_float(1), ini.get_value_float(2), ini.get_value_float(3));
	ReadOrientation(ini, 4, transform);
}

// The ship and its followers move (to their places in its formation);
// false: no such ship, or the player is not there.
bool Act_RelocateForm::execute()
{
	NpcShip* leader = mission->find_ship(ship);
	if (leader == nullptr || FindPlayer(mission->owner_client) == nullptr)
	{
		return false;
	}

	VectorSet<NpcDirectives*> followers;
	CollectFollowers(followers, leader->leader);

	const Formation* formation = reinterpret_cast<const Formation*>(leader->formation);
	for (NpcDirectives* follower : followers)
	{
		Vector offset;
		Matrix orientation;
		formation->get_placement(follower->formation_position, offset, orientation);

		Transform place = transform;
		place.set_position(transform.rotate_translate(offset));
		place.set_orientation(mul(transform, orientation));

		unsigned int system = mission->owner_player->get_system()->get_id();
		RelocateShip(follower->get_id(), system, place.get_position(), place.get_orientation());
	}
	return true;
}

Act_RelocateShip::Act_RelocateShip(MissionBase* mission) : TriggerAction(mission), ship("")
{
}

// "ship, x, y, z [, w, x, y, z]"
void Act_RelocateShip::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);
	transform.translation.set(ini.get_value_float(1), ini.get_value_float(2), ini.get_value_float(3));
	ReadOrientation(ini, 4, transform);
}

// False: no such ship.
bool Act_RelocateShip::execute()
{
	unsigned int id = mission->find_object_id(ship);
	if (IsNullID(id))
	{
		return false;
	}

	if (FindPlayer(mission->owner_client) != nullptr)
	{
		unsigned int system = mission->owner_player->get_system()->get_id();
		RelocateShip(id, system, transform.get_position(), transform.get_orientation());
	}
	return true;
}

// ---- The NPC ships' flight ------------------------------------------------

Act_SetFlee::Act_SetFlee(MissionBase* mission) : TriggerAction(mission), mode(2)
{
}

// "CLEAR, ship", "SET_POS, ship, x, y, z, distance, flag" or "SET_OBJ, ship,
// object, distance, flag".
void Act_SetFlee::read(INI_Reader& ini)
{
	const char* kind = ini.get_value_string(0);
	if (!_stricmp(kind, "CLEAR"))
	{
		mode = 2;
	}
	else if (!_stricmp(kind, "SET_POS"))
	{
		mode = 0;
	}
	else if (!_stricmp(kind, "SET_OBJ"))
	{
		mode = 1;
	}

	ship = ini.get_value_string(1);

	switch (mode)
	{
	case 0:
		position = Vector(ini.get_value_float(2), ini.get_value_float(3), ini.get_value_float(4));
		distance = ini.get_value_float(5);
		dock = ini.get_value_bool(6);
		break;

	case 1:
		object = ini.get_value_string(2);
		distance = ini.get_value_float(3);
		dock = ini.get_value_bool(4);
		break;
	}
}

bool Act_SetFlee::execute()
{
	NpcShip* npc = mission->find_ship(ship);
	if (npc == nullptr)
	{
		return true;
	}

	switch (mode)
	{
	case 0:
		npc->set_flee_position(position, distance);
		break;

	case 1:
	{
		unsigned int id = mission->find_object_id(object);
		if (!IsNullID(id))
		{
			npc->set_flee_object(id, distance, dock);
		}
		break;
	}

	case 2:
		npc->clear_flee();
		break;
	}
	return true;
}

Act_SetLifeTime::Act_SetLifeTime(MissionBase* mission) : TriggerAction(mission), lifetime(1.0f)
{
}

void Act_SetLifeTime::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);
	lifetime = ini.get_value_float(1);
}

// The ship of the name, else the mission's ships of the label.
bool Act_SetLifeTime::execute()
{
	NpcShip* npc = mission->find_ship(ship);
	if (npc != nullptr)
	{
		npc->set_despawn_time(lifetime);
		npc->set_despawn_timer(lifetime);
		return true;
	}

	unsigned int label = CreateID(ship.data);
	for (std::map<unsigned int, NpcShip*>::iterator it = mission->npc_ships.begin(); it != mission->npc_ships.end(); ++it)
	{
		if (it->second->has_label(label))
		{
			it->second->set_despawn_time(lifetime);
			it->second->set_despawn_timer(lifetime);
		}
	}
	return true;
}

Act_PilotParams::Act_PilotParams(MissionBase* mission) : TriggerAction(mission), mode(1)
{
}

// "ship, no_flee / normal_flee" (any other value: normal_flee).
void Act_PilotParams::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);

	const char* value = ini.get_value_string(1);
	for (const PilotParamName& entry : PILOT_PARAM_NAMES)
	{
		if (!_stricmp(value, entry.name))
		{
			mode = entry.mode;
			break;
		}
	}
}

bool Act_PilotParams::execute()
{
	NpcShip* npc = mission->find_ship(ship);
	if (npc != nullptr)
	{
		mission->set_pilot_params(npc, mode);
	}
	return true;
}

// ---- Meta behaviours and directives ---------------------------------------

Act_GiveMB::Act_GiveMB(MissionBase* mission) : TriggerAction(mission)
{
}

void Act_GiveMB::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);
	behavior.id = CreateID(ini.get_value_string(1));
}

// The first meta behaviour of the [MetaBehavior] (Mission::meta_behaviors) for
// the ship (its owner set for the call).
bool Act_GiveMB::execute()
{
	NpcShip* npc = mission->find_ship(ship);
	if (npc == nullptr)
	{
		return true;
	}

	std::map<unsigned int, RefList>::iterator it = mission->meta_behaviors.find(behavior.id);
	if (it == mission->meta_behaviors.end())
	{
		return true;
	}

	npc->cancel_directives();

	// (The shipped code sets the owner before it tests that the list has a
	// behaviour.)
	RefList::iterator first = it->second.begin();
	if (first != it->second.end())
	{
		MetaBehaviorInfo* info = static_cast<MetaBehaviorInfo*>(*first);
		info->owner = npc;
		npc->set_behavior(*info, true);
		info->owner = nullptr;
	}
	return true;
}

Act_GiveObjList::Act_GiveObjList(MissionBase* mission) : TriggerAction(mission), ship("")
{
}

void Act_GiveObjList::read(INI_Reader& ini)
{
	ship = ini.get_value_string(0);
	list.id = CreateID(ini.get_value_string(1));
}

// The directives of an [ObjList] (Mission::obj_lists) for a ship of the
// mission or the player's ship ("Player"); an NPC ship drops its meta
// behaviour for them.
bool Act_GiveObjList::execute()
{
	if (FindPlayer(mission->owner_client) == nullptr)
	{
		return true;
	}

	NpcDirectives* npc = mission->find_ship(ship);
	if (npc == nullptr && !_stricmp(PLAYER_NICKNAME, ship.data))
	{
		npc = mission->owner_player->ship;
	}
	if (npc == nullptr)
	{
		return true;
	}

	std::map<unsigned int, RefList>::iterator it = mission->obj_lists.find(list.id);
	if (it == mission->obj_lists.end())
	{
		return true;
	}

	if (npc->get_id() != mission->owner_player->get_ship_id())
	{
		static_cast<NpcShip*>(npc)->set_behavior(nullptr, true, false);
	}

	DirectiveList directives;
	for (RefCounted* directive : it->second.items)
	{
		directives.add(static_cast<NpcDirective*>(directive));
	}
	npc->set_directives(directives, static_cast<pub::AI::DirectivePriority>(0));
	return true;
}

// ---- Space scripts --------------------------------------------------------

Act_CallThorn::Act_CallThorn(MissionBase* mission) : TriggerAction(mission), object(""), script(""),
	position(0.0f, 0.0f, 0.0f), mode(0)
{
}

// "script [, object]" or "script, x, y, z" (whole numbers).
void Act_CallThorn::read(INI_Reader& ini)
{
	script = ini.get_value_string(0);

	if (!ini.is_value_empty(2))
	{
		object = PLAYER_NICKNAME.data;
		position = Vector(static_cast<float>(ini.get_value_int(1)), static_cast<float>(ini.get_value_int(2)),
			static_cast<float>(ini.get_value_int(3)));
		mode = 2;
	}
	else
	{
		if (!ini.is_value_empty(1))
		{
			object = ini.get_value_string(1);
		}
		else
		{
			object = PLAYER_NICKNAME.data;
		}
		mode = 1;
	}
}

// The space script; the player is held as for a static camera. False: no
// such object.
bool Act_CallThorn::execute()
{
	unsigned int id = mission->find_object_id(object);
	if (IsNullID(id))
	{
		return false;
	}

	pub::SpaceObj::RequestSpaceScript(id, position, static_cast<int>(mode), mission->owner_client, script);
	mission->hold_player();
	return true;
}
