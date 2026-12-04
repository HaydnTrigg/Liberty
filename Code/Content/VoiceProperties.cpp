#include <string.h>

#include <vector>

#include "ContentInternal.h"

/*
 * VoiceProperties.cpp
 *
 * The properties of the voices (the [mVoiceProp] sections of the voices
 * files): a voice's gender and roles (VoiceFlag) and how many variants it has
 * of a line.
 */

namespace
{
	std::vector<VoiceInfo> voices;

	// The "supports_roles" names.
	struct VoiceRole
	{
		const char* name;
		unsigned int flags;
	};

	const VoiceRole ROLES[] =
	{
		{ "combat_lev_1", VOICE_COMBAT_LEV_1 },
		{ "combat_lev_2", VOICE_COMBAT_LEV_2 },
		{ "combat_lev_3", VOICE_COMBAT_LEV_3 },
		{ "scan", VOICE_SCAN },
		{ "hail_hailee", VOICE_HAIL_HAILEE },
		{ "hail_dock", VOICE_HAIL_DOCK },
		{ "dockrequest_dock", VOICE_DOCKREQUEST_DOCK },
		{ "dockrequest_docker", VOICE_DOCKREQUEST_DOCKER },
		{ "behavior", VOICE_BEHAVIOR },
		{ "misc_chatter", VOICE_MISC_CHATTER },
		{ "fidget", VOICE_FIDGET },
		{ "combat_dock", VOICE_COMBAT_DOCK },
		{ "random_mission_ship", VOICE_RANDOM_MISSION_SHIP },
		{ "mission_commission", VOICE_MISSION_COMMISSION },
	};
}

// A voice that has an entry already gets the section's values added; a new
// one is added at the end of its section. The values before "voice" and a
// section without it are skipped. (The roles are compared with case.)
void LoadVoiceProperties(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("mVoiceProp"))
		{
			continue;
		}

		VoiceInfo* info = nullptr;
		VoiceInfo added;
		bool found = false;
		while (ini.read_value())
		{
			if (ini.is_value("voice"))
			{
				unsigned int voice;
				pub::GetVoiceID(voice, ini.get_value_string());
				info = FindVoiceInfo(voice);
				if (info == nullptr)
				{
					added = VoiceInfo();
					info = &added;
				}
				else
				{
					found = true;
				}
				info->voice = voice;
			}
			else if (info == nullptr)
			{
				continue;
			}
			else if (ini.is_value("gender"))
			{
				const char* gender = ini.get_value_string();
				if (_stricmp(gender, "male") == 0)
				{
					info->flags |= VOICE_MALE;
				}
				else if (_stricmp(gender, "female") == 0)
				{
					info->flags |= VOICE_FEMALE;
				}
			}
			else if (ini.is_value("supports_roles"))
			{
				for (unsigned int i = 0; !ini.is_value_empty(i); i++)
				{
					const char* role = ini.get_value_string(i);
					for (const VoiceRole& entry : ROLES)
					{
						if (strcmp(role, entry.name) == 0)
						{
							info->flags |= entry.flags;
							break;
						}
					}
				}
			}
			else if (ini.is_value("permutation_count"))
			{
				const unsigned int line = pub::GetNicknameId(ini.get_value_string(0));
				const unsigned int count = ini.get_value_int(1);
				info->lines.insert(std::map<unsigned int, unsigned int>::value_type(line, count));
			}
		}

		if (info != nullptr && !found)
		{
			voices.push_back(*info);
		}
	}
}

int VoiceInfo::get_line_count(const unsigned int& line) const
{
	std::map<unsigned int, unsigned int>::const_iterator it = lines.find(line);
	if (it != lines.end())
	{
		return it->second;
	}
	return 0;
}

bool VoiceInfo::has(unsigned int flags) const
{
	return (this->flags & flags) == flags;
}

VoiceInfo* FindVoiceInfo(const unsigned int& voice)
{
	for (VoiceInfo& info : voices)
	{
		if (info.voice == voice)
		{
			return &info;
		}
	}
	return nullptr;
}
