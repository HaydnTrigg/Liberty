#include <Common/INI_Reader.h>

#include "ContentInternal.h"

/*
 * BaseCharacters.cpp
 *
 * A scene script of a base (SceneInfo): the mission scripts load one, and
 * BaseInfo::start_scene plays it. Its file has a [CharacterEncounter]
 * section (the room, the lines of the scene and what follows it), a
 * [Reserve] section (the spots the scene keeps for itself) and a [Char]
 * section for each character it puts into the room.
 */

namespace
{
	// The NPC of a nickname (g_npc_characters), or null.
	const NpcCharacter* FindNpcCharacter(const char* nickname)
	{
		std::map<unsigned int, NpcCharacter>::const_iterator it = g_npc_characters.find(CreateID(nickname));
		return it != g_npc_characters.end() ? &it->second : nullptr;
	}

	// The room of "<value> [, base]": the base given or the scene's.
	unsigned int ReadRoom(INI_Reader& ini, unsigned int base)
	{
		const TString<64> room(ini.get_value_string(0));
		if (!ini.is_value_empty(1))
		{
			pub::GetBaseID(base, ini.get_value_string(1));
		}
		return pub::GF::FindLocation(base, room);
	}
}

SceneInfo::SceneInfo() : autoplay(false), text(0), nooffer_text(0), mission_text(0), relocate_location(0),
	start_room(0), rtc(0)
{
}

const char* SceneInfo::get_string(int id) const
{
	for (const SceneString& string : strings)
	{
		if (string.id == id)
		{
			return string.text.data;
		}
	}
	return nullptr;
}

bool SceneInfo::load(const char* file)
{
	INI_Reader ini;
	const bool opened = OpenDataIni(file, ini);
	if (!opened)
	{
		return false;
	}

	while (ini.read_header())
	{
		if (ini.is_header("CharacterEncounter"))
		{
			while (ini.read_value())
			{
				SceneString string;

				if (ini.is_value("Location"))
				{
					const TString<32> base_name(ini.get_value_string(0));
					const TString<64> room_name(ini.get_value_string(1));
					pub::GetBaseID(base, base_name);
					location = pub::GF::FindLocation(base, room_name);
					continue;
				}

				if (ini.is_value("action"))
				{
					string.id = 2;
				}
				else if (ini.is_value("walkup"))
				{
					string.id = 1;
				}
				else if (ini.is_value("greet"))
				{
					string.id = 0;
				}
				else if (ini.is_value("offer"))
				{
					string.id = 3;
				}
				else if (ini.is_value("decision"))
				{
					string.id = 4;
				}
				else if (ini.is_value("accept"))
				{
					string.id = 5;
				}
				else if (ini.is_value("decline") || ini.is_value("reject"))
				{
					string.id = 6;
				}
				else
				{
					if (ini.is_value("autoplay"))
					{
						autoplay = true;
					}
					else if (ini.is_value("mission_text_id"))
					{
						mission_text = ini.get_value_int(0);
						text = ini.get_value_int(0);
					}
					else if (ini.is_value("nooffer_text_id"))
					{
						nooffer_text = ini.get_value_int(0);
					}
					else if (ini.is_value("relocate_player"))
					{
						if (_stricmp(ini.get_value_string(0), "Spaceflight") == 0)
						{
							relocate_location = pub::GF::GetSpaceflightLocation();
						}
						else
						{
							relocate_location = ReadRoom(ini, base);
						}
					}
					else if (ini.is_value("start_room"))
					{
						start_room = ReadRoom(ini, base);
					}
					continue;
				}

				string.text = ini.get_value_string();
				strings.push_back(string);
			}
		}
		else if (ini.is_header("Reserve"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("spot"))
				{
					int placement;
					if (pub::GF::GetCharacterPlacementByName(location, ini.get_value_string(), placement) == 0)
					{
						users.push_back(placement);
					}
				}
			}
		}
		else if (ini.is_header("Char"))
		{
			SceneActor actor;

			while (ini.read_value())
			{
				if (ini.is_value("actor"))
				{
					// The fixture's type, and the NPC of that nickname unless
					// "npc" named one.
					actor.fixture = ini.get_value_string();
					if (actor.npc == nullptr)
					{
						actor.npc = FindNpcCharacter(ini.get_value_string());
					}
				}
				else if (ini.is_value("spot"))
				{
					pub::GF::GetCharacterPlacementByName(location, ini.get_value_string(), actor.placement);
				}
				else if (ini.is_value("npc"))
				{
					const NpcCharacter* npc = FindNpcCharacter(ini.get_value_string());
					if (npc != nullptr)
					{
						actor.npc = npc;
					}
				}
				else if (ini.is_value("fidget"))
				{
					actor.name = ini.get_value_string();
				}
			}

			actors.push_back(actor);
		}
	}

	return opened;
}
