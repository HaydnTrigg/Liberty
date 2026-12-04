#include <string.h>

#include <map>
#include <vector>

#include <Common/ObjectType.h>

#include "MissionScript/MissionScript.h"

/*
 * Vibes.cpp
 *
 * The attitudes of the story missions: the REP_* names of the scripts, the
 * vibe of two objects (MissionBase::set_vibe) and the actions that set
 * vibes and reputations (Act_SetVibe, Act_SetVibeLbl, Act_SetVibeLblToShip,
 * Act_SetVibeShipToLbl, Act_SetVibeOfferBaseHack, Act_SetRep).
 */

// The attitude of a REP_* name; -2 for any other text.
float MissionBase::get_rep_value(const TString<64>& name)
{
	if (!_stricmp(name.data, "REP_HOSTILE_MAXIMUM"))
	{
		return REP_HOSTILE_MAXIMUM;
	}
	if (!_stricmp(name.data, "REP_HOSTILE_THRESHOLD"))
	{
		return REP_HOSTILE;
	}
	if (!_stricmp(name.data, "REP_NEUTRAL_HOSTILE"))
	{
		return ATTITUDE_NEUTRAL_MIN;
	}
	if (!_stricmp(name.data, "REP_NEUTRAL"))
	{
		return REP_NEUTRAL;
	}
	if (!_stricmp(name.data, "REP_NEUTRAL_FRIENDLY"))
	{
		return ATTITUDE_NEUTRAL_MAX;
	}
	if (!_stricmp(name.data, "REP_FRIEND_THRESHOLD"))
	{
		return REP_FRIENDLY;
	}
	if (!_stricmp(name.data, "REP_FRIEND_MAXIMUM"))
	{
		return REP_FRIEND_MAXIMUM;
	}
	return -2.0f;
}

float ReadRepValue(INI_Reader& ini, unsigned int index, MissionBase* mission)
{
	if (IsNumber(ini.get_value_string(index)))
	{
		return ini.get_value_float(index);
	}
	return mission->get_rep_value(ini.get_value_string(index));
}

namespace
{
	// A solar that is not one of the mission's own: its reputation joins the
	// mission's vibe reputations.
	void AddSolarRep(Mission& mission, unsigned int object)
	{
		if (IsNullID(object))
		{
			return;
		}

		unsigned int type = 0;
		pub::SpaceObj::GetType(object, type);
		if ((type & OBJ_SOLARS) != 0 && mission.find_solar(object) == nullptr)
		{
			int rep = -1;
			pub::SpaceObj::GetSolarRep(object, rep);
			mission.vibe_groups.insert(rep);
		}
	}
}

float MissionBase::set_vibe(unsigned int object1, unsigned int object2, float min, float max)
{
	float attitude = SetRandomAttitude(object1, object2, min, max);

	// The followers of an NPC leader get the same attitude.
	NpcShip* ship = find_ship(object1);
	if (ship != nullptr && (ship->formation_position == 0 || ship->leader == -1))
	{
		VectorSet<NpcDirectives*> followers;
		CollectFollowers(followers, ship->get_leader_id());
		for (NpcDirectives* follower : followers)
		{
			SetRandomAttitude(follower->get_id(), object2, attitude, attitude);
		}
	}

	AddSolarRep(*this, object1);
	AddSolarRep(*this, object2);
	return attitude;
}

// ---- Act_SetVibe ----------------------------------------------------------

Act_SetVibe::Act_SetVibe(MissionBase* mission) : TriggerAction(mission), object1(""), object2("")
{
	min = 0.0f;
	max = 0.0f;
}

void Act_SetVibe::read(INI_Reader& ini)
{
	object1 = ini.get_value_string(0);
	object2 = ini.get_value_string(1);

	min = ReadRepValue(ini, 2, mission);
	max = min;
	if (!ini.is_value_empty(3))
	{
		max = ReadRepValue(ini, 3, mission);
	}
}

bool Act_SetVibe::execute()
{
	unsigned int id1 = mission->find_object_id(object1);
	unsigned int id2 = mission->find_object_id(object2);

	if (!IsNullID(id1) && !IsNullID(id2))
	{
		mission->set_vibe(id1, id2, min, max);
	}
	return true;
}

// ---- Act_SetVibeLbl -------------------------------------------------------

Act_SetVibeLbl::Act_SetVibeLbl(MissionBase* mission) : TriggerAction(mission)
{
	min = 0.0f;
	max = 0.0f;
}

void Act_SetVibeLbl::read(INI_Reader& ini)
{
	label1 = ini.get_value_string(0);
	label2 = ini.get_value_string(1);

	min = ReadRepValue(ini, 2, mission);
	max = min;
	if (!ini.is_value_empty(3))
	{
		max = ReadRepValue(ini, 3, mission);
	}
}

// The mission's ships of label1 towards its ships and solars of label2, then
// its solars of label1 towards its ships of label2.
bool Act_SetVibeLbl::execute()
{
	for (std::map<unsigned int, NpcShip*>::iterator it = mission->npc_ships.begin(); it != mission->npc_ships.end(); ++it)
	{
		NpcShip* ship = it->second;
		if (!ship->has_label(label1.id))
		{
			continue;
		}

		for (std::map<unsigned int, NpcShip*>::iterator other = mission->npc_ships.begin();
			other != mission->npc_ships.end(); ++other)
		{
			NpcShip* target = other->second;
			if (target != nullptr && target->has_label(label2.id) && !IsNullID(ship->get_id()) &&
				!IsNullID(target->get_id()))
			{
				mission->set_vibe(ship->get_id(), target->get_id(), min, max);
			}
		}

		for (MissionSolar& solar : mission->solars)
		{
			if (solar.has_label(label2.id) && !IsNullID(ship->get_id()) && !IsNullID(solar.id))
			{
				mission->set_vibe(ship->get_id(), solar.id, min, max);
			}
		}
	}

	for (MissionSolar& solar : mission->solars)
	{
		if (!solar.has_label(label1.id))
		{
			continue;
		}

		for (std::map<unsigned int, NpcShip*>::iterator it = mission->npc_ships.begin(); it != mission->npc_ships.end();
			++it)
		{
			NpcShip* target = it->second;
			if (target->has_label(label2.id) && !IsNullID(solar.id) && !IsNullID(target->get_id()))
			{
				mission->set_vibe(solar.id, target->get_id(), min, max);
			}
		}
	}
	return true;
}

// ---- Act_SetVibeLblToShip / Act_SetVibeShipToLbl ------------------------------

Act_SetVibeLblToShip::Act_SetVibeLblToShip(MissionBase* mission) : TriggerAction(mission), object("")
{
}

void Act_SetVibeLblToShip::read(INI_Reader& ini)
{
	label = ini.get_value_string(0);
	object = ini.get_value_string(1);

	min = ReadRepValue(ini, 2, mission);
	max = min;
	if (!ini.is_value_empty(3))
	{
		max = ReadRepValue(ini, 3, mission);
	}
}

// The objects of the label (Mission::label_objects: label -> object) towards the
// object.
bool Act_SetVibeLblToShip::execute()
{
	unsigned int id = mission->find_object_id(object);

	for (std::multimap<unsigned int, unsigned int>::iterator it = mission->label_objects.lower_bound(label.id);
		it != mission->label_objects.upper_bound(label.id); ++it)
	{
		if (!IsNullID(it->second) && !IsNullID(id))
		{
			mission->set_vibe(it->second, id, min, max);
		}
	}
	return true;
}

Act_SetVibeShipToLbl::Act_SetVibeShipToLbl(MissionBase* mission) : TriggerAction(mission), object("")
{
}

void Act_SetVibeShipToLbl::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	label = ini.get_value_string(1);

	min = ReadRepValue(ini, 2, mission);
	max = min;
	if (!ini.is_value_empty(3))
	{
		max = ReadRepValue(ini, 3, mission);
	}
}

// The object towards the objects of the label.
bool Act_SetVibeShipToLbl::execute()
{
	unsigned int id = mission->find_object_id(object);

	for (std::multimap<unsigned int, unsigned int>::iterator it = mission->label_objects.lower_bound(label.id);
		it != mission->label_objects.upper_bound(label.id); ++it)
	{
		if (!IsNullID(id) && !IsNullID(it->second))
		{
			mission->set_vibe(id, it->second, min, max);
		}
	}
	return true;
}

// ---- Act_SetVibeOfferBaseHack ---------------------------------------------

Act_SetVibeOfferBaseHack::Act_SetVibeOfferBaseHack(MissionBase* mission) : TriggerAction(mission), base(0)
{
}

void Act_SetVibeOfferBaseHack::read(INI_Reader& ini)
{
	base = pub::GetNicknameId(ini.get_value_string(0));
}

// The base's reputation is friendly (1) to the player in space.
bool Act_SetVibeOfferBaseHack::execute()
{
	if (mission->owner_player != nullptr && FindPlayer(mission->owner_client) != nullptr && mission->owner_player->ship != nullptr)
	{
		int base_rep = -1;
		int player_rep = -1;
		if (pub::SpaceObj::GetSolarRep(base, base_rep) == 0 && pub::Player::GetRep(mission->owner_client, player_rep) == 0)
		{
			pub::Reputation::SetAttitude(base_rep, player_rep, REP_FRIEND_MAXIMUM);
		}
	}
	return true;
}

// ---- Act_SetRep -----------------------------------------------------------

Act_SetRep::Act_SetRep(MissionBase* mission) : TriggerAction(mission), object(""), faction(0), value(0.0f)
{
}

void Act_SetRep::read(INI_Reader& ini)
{
	object = ini.get_value_string(0);
	faction_name = ini.get_value_string(1);
	pub::Reputation::GetReputationGroup(faction, ini.get_value_string(1));

	if (ini.is_number(ini.get_value_string(2)))
	{
		value = ini.get_value_float(2);
	}
	else
	{
		value = mission->get_rep_value(ini.get_value_string(2));
	}
}

// The reputation of the object (or of the player: "Player") with the
// faction; false if the object is unknown (and not the player) or the
// faction is.
bool Act_SetRep::execute()
{
	unsigned int id = mission->find_object_id(object);
	bool player = !strcmp(object.data, PLAYER_NICKNAME);

	if (IsNullID(id) && !player)
	{
		return false;
	}
	if (IsNullID(faction))
	{
		return false;
	}

	int rep;
	int result;
	if (player && FindPlayer(mission->owner_client) != nullptr)
	{
		result = pub::Player::GetRep(mission->owner_client, rep);
	}
	else
	{
		result = pub::SpaceObj::GetRep(id, rep);
	}

	if (result == 0)
	{
		pub::Reputation::SetReputation(rep, faction, value);
	}
	return true;
}
