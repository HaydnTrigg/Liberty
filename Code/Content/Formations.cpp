#include <Common/INI_Reader.h>

#include "ContentInternal.h"

/*
 * Formations.cpp
 *
 * The formations of missions\formations.ini ([Formation] sections): the
 * positions the NPC ships and the players' ships of a group fly at, relative
 * to the leader. LoadContentData reads them, the random encounters and the
 * mission scripts form up their ships in them.
 */

namespace
{
	// The formations by nickname id.
	std::map<unsigned int, Formation> formations;
}

// The "debug" value of the story's save data (Story reads and writes it).
bool g_story_debug = false;

int Formation::count_player_positions() const
{
	int count = 0;
	for (const FormationPos& position : positions)
	{
		if (position.player)
		{
			count++;
		}
	}
	return count;
}

int Formation::count_npc_positions() const
{
	int count = 0;
	for (const FormationPos& position : positions)
	{
		if (!position.player)
		{
			count++;
		}
	}
	return count;
}

// The position 'index' in the formation's frame.
Vector Formation::get_position(unsigned int index) const
{
	if (index < positions.size())
	{
		return mul(orient, positions[index].pos) + pos;
	}
	return Vector(0.0f, 0.0f, 0.0f);
}

// The position and orientation 'index' in the formation's frame (false if
// there is none).
bool Formation::get_placement(unsigned int index, Vector& position, Matrix& orientation) const
{
	if (index >= positions.size())
	{
		return false;
	}
	position = mul(orient, positions[index].pos) + pos;
	orientation = mul(orient, positions[index].orient);
	return true;
}

// (As shipped: the index is not checked.)
bool Formation::is_player_position(unsigned int index) const
{
	return positions[index].player;
}

void ReadFormation(INI_Reader& ini)
{
	Formation formation;
	ID_String nickname;
	Matrix orient;
	orient.set_identity();

	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname = ID_String(ini.get_value_string());
			formation.id = nickname;
		}
		else if (ini.is_value("pos") || ini.is_value("pl_pos"))
		{
			formation.positions.push_back(FormationPos(ini.get_vector(), orient, ini.is_value("pl_pos")));
		}
	}

	formations.insert(std::map<unsigned int, Formation>::value_type(nickname.get_id(), formation));
}

void ClearFormations()
{
	formations.clear();
}

Formation* FindFormation(const unsigned int& id)
{
	std::map<unsigned int, Formation>::iterator it = formations.find(id);
	return it != formations.end() ? &it->second : nullptr;
}
