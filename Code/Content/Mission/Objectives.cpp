#include <stdio.h>
#include <string.h>

#include <iterator>
#include <vector>

#include <Common/INI_Reader.h>

#include "Mission/Mission.h"
#include "PlayerClasses.h"

/*
 * Mission/Objectives.cpp
 *
 * The objectives a mission shows its players: the eight types (their
 * [NNObjective] values in the save game and their texts), the owning lists,
 * the per-player record that sends them (pub::Player::SetMissionObjectives),
 * and the nav path objectives of a route (Mission::set_route_objectives).
 */

// ---- The objectives ------------------------------------------------------------

MissionObjective::MissionObjective(Mission* mission) : hidden(false), ids(0), index(-1), mission(mission), player(nullptr)
{
	objective.unknown00 = 4;
	if (mission != nullptr)
	{
		player = mission->owner_player;
	}
}

// The same type and the same text.
bool MissionObjective::equals(MissionObjective& other)
{
	return get_type() == other.get_type() && objective.text == other.objective.text;
}

bool CreateObjective(int type, Mission* mission, MissionObjective** objective)
{
	switch (type)
	{
	case 1:
		*objective = new BaseObjective(mission);
		break;
	case 2:
		*objective = new NavMarkerObjective(mission);
		break;
	case 3:
		*objective = new IdsObjective(mission);
		break;
	case 4:
		*objective = new RepInstObjective(mission);
		break;
	case 5:
		*objective = new ObjectObjective(mission);
		break;
	case 6:
		*objective = new ObjectObjective6(mission);
		break;
	case 7:
		*objective = new TextObjective(mission);
		break;
	case 8:
		*objective = new NumberObjective(mission);
		break;
	}
	return *objective != nullptr;
}

// "base, <base>, <ids>": the base as a number or a nickname.
void BaseObjective::read(INI_Reader& ini)
{
	const TString<64> value = ini.get_value_string(1);
	if (IsNumber(value))
	{
		base = ini.get_value_int(1);
	}
	else
	{
		pub::GetBaseID(base, value);
	}
	ids = ini.get_value_int(2);
}

void BaseObjective::write(FILE* file)
{
	fprintf(file, "%u, ", base);
	fprintf(file, "%d", ids);
}

bool BaseObjective::update_text()
{
	objective.text.clear();
	objective.text.begin_mad_lib(ids);
	objective.text.append_base(base);
	objective.text.end_mad_lib();
	return true;
}

// The nav marker of the values from 'first' on: the system (a number or a
// nickname), the ids, the marker's second value, the position.
static void ReadNavMarker(INI_Reader& ini, FmtStr::NavMarker& marker, unsigned int& ids)
{
	const TString<64> value = ini.get_value_string(1);
	if (IsNumber(value))
	{
		marker.system = ini.get_value_int(1);
	}
	else
	{
		pub::GetSystemID(marker.system, value);
	}
	ids = ini.get_value_int(2);
	marker.idsName = ini.get_value_int(3);
	marker.pos = Vector(static_cast<float>(ini.value_num(4)), static_cast<float>(ini.value_num(5)),
		static_cast<float>(ini.value_num(6)));
}

static void WriteNavMarker(FILE* file, const FmtStr::NavMarker& marker, unsigned int ids)
{
	fprintf(file, "%u, ", marker.system);
	fprintf(file, "%d, ", ids);
	fprintf(file, "%d, ", marker.idsName);
	fprintf(file, "%f, %f, %f", marker.pos.x, marker.pos.y, marker.pos.z);
}

// "navmarker, <system>, <ids>, <idsName>, <x>, <y>, <z>"
void NavMarkerObjective::read(INI_Reader& ini)
{
	ReadNavMarker(ini, marker, ids);
}

void NavMarkerObjective::write(FILE* file)
{
	WriteNavMarker(file, marker, ids);
}

bool NavMarkerObjective::update_text()
{
	objective.text.clear();
	objective.text.begin_mad_lib(ids);
	objective.text.append_nav_marker(marker);
	objective.text.end_mad_lib();
	return true;
}

// "ids, <ids>"
void IdsObjective::read(INI_Reader& ini)
{
	ids = ini.get_value_int(1);
}

void IdsObjective::write(FILE* file)
{
	fprintf(file, "%d", ids);
}

bool IdsObjective::update_text()
{
	objective.text.clear();
	objective.text.begin_mad_lib(ids);
	objective.text.append_string(ids);
	objective.text.end_mad_lib();
	return true;
}

// "rep_inst, <system>, <ids>, <idsName>, <x>, <y>, <z>, <object>"
void RepInstObjective::read(INI_Reader& ini)
{
	ReadNavMarker(ini, marker, ids);
	object = ini.get_value_string(7);
}

void RepInstObjective::write(FILE* file)
{
	WriteNavMarker(file, marker, ids);
	fprintf(file, ", ");
	fprintf(file, "%s", object.data);
}

// The reputation of the object (a ship, loot or solar of the mission; -1 if
// it is not there) at the nav marker.
bool RepInstObjective::update_text()
{
	const unsigned int id = mission->find_object_id(object);

	int rep = -1;
	if (!IsNullID(id) && pub::SpaceObj::GetRep(id, rep) != 0)
	{
		rep = -1;
	}

	objective.text.clear();
	objective.text.begin_mad_lib(ids);
	objective.text.append_rep_instance(rep);
	objective.text.append_nav_marker(marker);
	objective.text.end_mad_lib();
	return true;
}

// "<ids>, <system>, <rep>, <idsName>, <marker system>, <x>, <y>, <z> END"
void ObjectObjective::read(INI_Reader& ini)
{
	ids = ini.get_value_int(1);
	system = ini.get_value_int(2);
	rep = ini.get_value_int(3);
	marker.idsName = ini.get_value_int(4);
	marker.system = ini.get_value_int(5);
	marker.pos = Vector(static_cast<float>(ini.value_num(6)), static_cast<float>(ini.value_num(7)),
		static_cast<float>(ini.value_num(8)));
}

void ObjectObjective::write(FILE* file)
{
	fprintf(file, "%d, ", ids);
	fprintf(file, "%u, ", system);
	fprintf(file, "%u, ", rep);
	fprintf(file, "%d, ", marker.idsName);
	fprintf(file, "%u, ", marker.system);
	fprintf(file, "%f, %f, %f ", marker.pos.x, marker.pos.y, marker.pos.z);
	fprintf(file, "END");
}

// The system, the object's reputation (only while the player has a ship),
// the nav marker.
bool ObjectObjective::update_text()
{
	objective.text.clear();
	objective.text.begin_mad_lib(ids);
	objective.text.append_system(system);
	if (FindPlayer(mission->owner_client) != nullptr && player->ship != nullptr && rep != -1)
	{
		objective.text.append_rep_instance(rep);
	}
	objective.text.append_nav_marker(marker);
	objective.text.end_mad_lib();
	return true;
}

bool TextObjective::update_text()
{
	objective.text.clear();
	objective.text = text;
	return true;
}

bool NumberObjective::update_text()
{
	objective.text.clear();
	objective.text.begin_mad_lib(ids);
	objective.text.append_int(number);
	objective.text.end_mad_lib();
	return true;
}

// ---- The save game -----------------------------------------------------------------

// "nickname" (a number or a nickname), "type" (a number or navmarker / base
// / ids / rep_inst, then the type's values), "state" (a number, or ACTIVE /
// HIDDEN: state 10, shown or hidden), "hidden".
void ReadObjective(INI_Reader& ini, Mission* mission, ObjectiveList& objectives)
{
	ID_String id;
	bool hidden = false;
	MissionObjective* objective = nullptr;
	// (The state the objective is made with when the section has none: the
	// shipped code left it uninitialised, BUGS.md.)
	int state = 4;

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			id.id = LegacyAtoi(ini.get_value_string(0));
			if (id.id == 0)
			{
				id.id = CreateID(ini.get_value_string(0));
			}
		}
		else if (ini.is_value("type"))
		{
			const TString<64> value = ini.get_value_string(0);
			int type = 0;

			if (IsNumber(value))
			{
				type = ini.get_value_int(0);
			}
			else if (_stricmp(ini.get_value_string(0), "navmarker") == 0)
			{
				type = 2;
			}
			else if (_stricmp(ini.get_value_string(0), "base") == 0)
			{
				type = 1;
			}
			else if (_stricmp(ini.get_value_string(0), "ids") == 0)
			{
				type = 3;
			}
			else if (_stricmp(ini.get_value_string(0), "rep_inst") == 0)
			{
				type = 4;
			}

			if (type != 0)
			{
				// A second "type" line replaces the objective; a number that
				// is no type makes none.
				delete objective;
				objective = nullptr;
				if (CreateObjective(type, mission, &objective))
				{
					objective->read(ini);
				}
			}
		}
		else if (ini.is_value("state"))
		{
			const TString<64> value = ini.get_value_string(0);
			if (IsNumber(value))
			{
				state = ini.get_value_int(0);
			}
			else
			{
				state = 10;
				if (_stricmp("ACTIVE", ini.get_value_string(0)) == 0)
				{
					hidden = false;
				}
				else if (_stricmp("HIDDEN", ini.get_value_string(0)) == 0)
				{
					hidden = true;
				}
			}
		}
		else if (ini.is_value("hidden"))
		{
			hidden = ini.get_value_bool(0);
		}
	}

	if (objective != nullptr)
	{
		objective->id = id;
		objective->set_type(state);
		objective->hidden = hidden;
		objectives.insert(objectives.end(), objective);
	}
}

void WriteObjectives(FILE* file, ObjectiveList& objectives)
{
	for (MissionObjective* objective : objectives)
	{
		fprintf(file, "[NNObjective]\n");
		fprintf(file, "nickname = %u\n", objective->id.id);
		fprintf(file, "type = %d, ", objective->get_type());
		objective->write(file);
		fprintf(file, "\n");
		fprintf(file, "state = %d\n", objective->objective.unknown00);
		fprintf(file, "hidden = %d\n", objective->hidden ? 1 : 0);
		fprintf(file, "\n");
	}
}

bool IsNumber(const char* text)
{
	return text != nullptr && text[0] != 0 && ((text[0] >= '0' && text[0] <= '9') || text[0] == '-');
}

// ---- The objective lists -------------------------------------------------------------

ObjectiveList::ObjectiveList()
{
}

ObjectiveList& ObjectiveList::operator=(const ObjectiveList& other)
{
	delete_all();
	for (MissionObjective* objective : other)
	{
		push_back(objective->clone());
	}
	return *this;
}

void ObjectiveList::delete_all()
{
	for (List::iterator it = begin(); it != end(); it = erase(it))
	{
		delete *it;
	}
}

// Deletes the objectives of [first, last).
void ObjectiveList::delete_range(List::iterator first, List::iterator last)
{
	while (first != last)
	{
		delete *first;
		first = erase(first);
	}
}

// Clones of the other list's objectives, for 'mission', before 'where'.
void ObjectiveList::insert_clones(List::iterator where, const ObjectiveList& other, Mission* mission)
{
	for (MissionObjective* objective : other)
	{
		MissionObjective* clone = objective->clone();
		clone->mission = mission;
		List::insert(where, clone);
	}
}

// A new objective of a type at the end (null for an unknown type).
MissionObjective* ObjectiveList::create(int type, Mission* mission)
{
	MissionObjective* objective = nullptr;
	CreateObjective(type, mission, &objective);
	if (objective != nullptr)
	{
		push_back(objective);
	}
	return objective;
}

void ObjectiveList::delete_front()
{
	if (!empty())
	{
		delete List::front();
		pop_front();
	}
}

// The type of the first objective (0: none).
int ObjectiveList::front_type()
{
	return !empty() ? List::front()->get_type() : 0;
}

MissionObjective* ObjectiveList::front()
{
	return !empty() ? List::front() : nullptr;
}

// ---- The players' records ---------------------------------------------------------------

MissionPlayer::~MissionPlayer()
{
	objectives28.delete_all();
}

void MissionPlayer::clear_objectives()
{
	objectives.delete_all();
}

// The player is sent a single empty text objective (state 137) instead of
// his own, which are kept.
void MissionPlayer::send_temporary_objective()
{
	ObjectiveListEx saved(objectives);
	ObjectiveListEx temporary;
	temporary.create(7, mission)->set_type(137);

	objectives = temporary;
	send_objectives();
	objectives = saved;
}

// pub::Player::SetMissionObjectives with the shown objectives (not hidden,
// with a text), each one's index among them set (-1: hidden); only while
// the player has no other mission. While resending is clear an objective
// with state bit 0x10 is remembered in objectives28 (a clone of each new
// one); one already known loses bit 0x100, else 0x20 and then 0x40 or 0x10;
// a new one loses 0x40. An objective of ids 1 gets state 9 (keeping 0x80).
void MissionPlayer::send_objectives()
{
	if (mission == nullptr || !FindPlayer(mission->owner_client))
	{
		return;
	}
	if (record->get_mission() != mission->id && record->get_mission() != 0)
	{
		return;
	}

	mission->resend_timer = 0.0f;

	unsigned int count = 0;
	for (MissionObjective* objective : objectives)
	{
		if (!objective->hidden && objective->update_text())
		{
			count++;
		}
	}

	if (count == 0)
	{
		pub::Player::SetMissionObjectives(id, mission->id, nullptr, 0, mission->mission_title, mission->mission_type,
			mission->mission_offer);
		return;
	}

	std::vector<pub::Player::MissionObjective> list(count);
	int index = 0;

	for (MissionObjective* objective : objectives)
	{
		if (objective->hidden)
		{
			objective->index = -1;
			continue;
		}

		unsigned int& state = objective->objective.unknown00;
		if (!resending && (state & 0x10))
		{
			bool known = false;
			for (MissionObjective* sent : objectives28)
			{
				if (sent->equals(*objective))
				{
					known = true;
					break;
				}
			}

			if (known)
			{
				if (state & 0x100)
				{
					state &= ~0x100u;
				}
				else
				{
					if (state & 0x20)
					{
						state &= ~0x20u;
					}
					if (state & 0x40)
					{
						state &= ~0x40u;
					}
					else
					{
						state &= ~0x10u;
					}
				}
			}
			else
			{
				if (state & 0x40)
				{
					state &= ~0x40u;
				}
				objectives28.push_back(objective->clone());
			}
		}

		if (objective->ids == 1)
		{
			state = (state & 0x80) | 9;
		}
		objective->index = index;
		list[index] = objective->objective;
		index++;
	}

	pub::Player::SetMissionObjectives(id, mission->id, list.data(), count, mission->mission_title, mission->mission_type,
		mission->mission_offer);
}

// While set, objectives28 is not kept (clearing deletes it).
void MissionPlayer::set_resending(bool flag)
{
	resending = flag;
	if (!flag)
	{
		objectives28.delete_all();
	}
}

bool MissionPlayer::is_resending()
{
	return resending;
}

// ---- The nav path of a route ---------------------------------------------------------------

// The nav path objectives (type 5) of a route replace the old ones (the
// run of type 5 objectives from the first): a trade lane gives two, its
// entry and exit rings (the first leg 'first_ids' / 'first_state', the
// others 'lane_ids' / 'lane_state'), a point one ('point_ids' /
// 'point_state', with the reputation of 'target'). Each names the system
// 'target' leads to (a jump gate or hole), or this one. An empty route only
// deletes the old ones. False: nothing changed (no old path and an empty
// route, or the route starts where the old path did).
bool Mission::set_route_objectives(SystemInfo* system, std::list<GuideWaypoint>* path, ObjectiveList* objectives, int first_ids,
	int lane_ids, int point_ids, unsigned int target, int first_state, int lane_state, int point_state,
	const ObjectiveList::List::iterator* after)
{
	ObjectiveList::List::iterator first = objectives->begin();
	while (first != objectives->end() && (*first)->get_type() != 5)
	{
		++first;
	}
	ObjectiveList::List::iterator last = first;
	while (last != objectives->end() && (*last)->get_type() == 5)
	{
		++last;
	}

	if (path->empty())
	{
		if (first == objectives->end())
		{
			return false;
		}
		objectives->delete_range(first, last);
		return true;
	}

	if (first != objectives->end())
	{
		const GuideWaypoint& start = path->front();
		const Vector position = start.kind == 1 ? start.end : start.start;
		if (position.equal(static_cast<ObjectObjective*>(*first)->marker.pos, 1.0f))
		{
			return false;
		}
		objectives->delete_range(first, last);
	}

	const ObjectiveList::List::iterator where = after != nullptr ? std::next(*after) : objectives->begin();

	unsigned int connected = system->get_id();
	if (target != 0 && GetJumpDestination(system->get_id(), target, connected) != 0)
	{
		connected = system->get_id();
	}

	// A new nav objective before 'where'.
	auto add = [&]() -> ObjectObjective*
	{
		MissionObjective* objective = nullptr;
		CreateObjective(5, this, &objective);
		objectives->insert(where, objective);
		return static_cast<ObjectObjective*>(objective);
	};

	// Its place: a position in this system, and the system it leads to.
	auto place = [&](ObjectObjective* objective, const Vector& position)
	{
		objective->system = connected;
		objective->marker.idsName = 1;
		objective->marker.pos = position;
		objective->marker.system = system->get_id();
	};

	for (std::list<GuideWaypoint>::iterator waypoint = path->begin(); waypoint != path->end(); ++waypoint)
	{
		ObjectObjective* objective = add();

		if (waypoint->kind == 0)
		{
			if (waypoint == path->begin())
			{
				objective->set_type(first_state);
				objective->ids = first_ids;
			}
			else
			{
				objective->set_type(lane_state);
				objective->ids = lane_ids;
			}

			int rep = -1;
			pub::SpaceObj::GetRep(waypoint->start_ring, rep);
			objective->rep = rep;
			place(objective, waypoint->start);

			ObjectObjective* exit = add();
			rep = -1;
			pub::SpaceObj::GetRep(waypoint->end_ring, rep);
			exit->set_type(lane_state);
			exit->ids = lane_ids;
			exit->rep = rep;
			place(exit, waypoint->end);
		}
		else if (waypoint->kind == 1)
		{
			int rep = -1;
			if (target != 0)
			{
				pub::SpaceObj::GetRep(target, rep);
			}
			objective->set_type(point_state);
			objective->ids = point_ids;
			objective->rep = rep;
			place(objective, waypoint->end);
		}
	}
	return true;
}
