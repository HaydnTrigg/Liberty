#include <Common/INI_Reader.h>

#include "PlayerClasses.h"

/*
 * SystemNicknames.cpp
 *
 * The dialogs of the missions ([Dialog] sections): which object of the
 * mission's system says which voice line to whom, in which order. A dialog
 * starts by handing each speaker's NPC object the comm list of its lines
 * (each line waits for the one before it) and sending the first line.
 */

std::map<unsigned int, Dialog> g_dialogs;

namespace
{
	// The object of a name of a dialog in the system and its id: for "Player"
	// the ship of the player whose ship the system names so, or else of
	// 'player'. False only when "Player" finds no player at all ('object' is
	// left as it was then).
	bool FindDialogObject(SystemInfo* system, const TString<48>& name, unsigned int mission, unsigned int player,
		ObjDistance*& object, unsigned int& id)
	{
		id = system->find_object_id(name, mission);
		if (!(name == PLAYER_NICKNAME))
		{
			object = system->find_object(id);
			return true;
		}

		MPlayer* found = FindPlayerByShip(id);
		if (found == nullptr)
		{
			found = FindPlayer(player);
		}
		if (found == nullptr)
		{
			return false;
		}

		object = found->ship;
		if (object != nullptr)
		{
			id = object->get_id();
		}
		return true;
	}
}

// The values of a [Dialog] section behind its "nickname" (the mission reads
// that one).
void Dialog::read(INI_Reader& ini)
{
	unsigned int previous = 0;

	while (ini.read_value())
	{
		if (ini.is_value("line"))
		{
			DialogLine line;
			line.speaker = ini.get_value_string(0);
			line.listener = ini.get_value_string(1);
			line.comm.id = previous;
			line.comm.voice = pub::GetNicknameId(ini.get_value_string(2));
			line.first = IsNullID(previous);
			lines[line.speaker].push_back(line);

			previous = line.comm.voice;
		}
		else if (ini.is_value("system"))
		{
			unsigned int id;
			pub::GetSystemID(id, ini.get_value_string(0));
			system = GetSystemInfo(id);
		}
	}
}

// Hands every speaker's NPC object the comms of its lines and sends the first
// line. False if an object is missing or the player is in another system
// (what could be set up is set up all the same).
bool Dialog::start(const unsigned int& player)
{
	bool ok = true;

	const MPlayer* mplayer = FindPlayer(player);
	if (mplayer != nullptr)
	{
		const SystemInfo* player_system = mplayer->get_system();
		if (player_system != nullptr && system != nullptr && player_system->get_id() != system->get_id())
		{
			ok = false;
		}
	}

	if (!ok || system == nullptr)
	{
		return ok;
	}

	ObjDistance* speaker = nullptr;
	unsigned int receiver = 0;
	unsigned int voice = 0;

	for (std::pair<const TString<48>, std::vector<DialogLine>>& entry : lines)
	{
		std::vector<ObjDistance::Comm> comms;

		for (DialogLine& line : entry.second)
		{
			ObjDistance* listener = nullptr;
			unsigned int listener_id;
			FindDialogObject(system, line.listener, client, player, listener, listener_id);

			if (listener == nullptr)
			{
				ok = false;
			}
			else
			{
				line.comm.receiver = listener_id;
				if (line.first)
				{
					unsigned int speaker_id;
					if (!FindDialogObject(system, line.speaker, client, player, speaker, speaker_id) || speaker == nullptr)
					{
						ok = false;
					}
					receiver = line.comm.receiver;
					voice = line.comm.voice;
				}
			}

			comms.push_back(line.comm);
		}

		ObjDistance* owner = nullptr;
		unsigned int owner_id;
		FindDialogObject(system, entry.first, client, player, owner, owner_id);
		if (owner != nullptr)
		{
			owner->set_comms(comms);
		}
		else
		{
			ok = false;
		}
	}

	if (speaker != nullptr)
	{
		// A player's ship gets the line after a second, any other object after
		// half a second.
		float delay = 0.5f;
		for (const std::pair<const unsigned int, MPlayer*>& entry : g_players)
		{
			if (receiver == entry.second->get_ship_id())
			{
				delay = 1.0f;
				break;
			}
		}

		system->send_comm(speaker->get_id(), receiver, voice, 0, 0, nullptr, delay);
	}

	return ok;
}

bool StartDialog(const unsigned int& dialog, const unsigned int& player)
{
	std::map<unsigned int, Dialog>::iterator it = g_dialogs.find(dialog);
	return it != g_dialogs.end() && it->second.start(player);
}
