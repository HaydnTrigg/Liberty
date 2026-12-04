#include <algorithm>

#include "SpaceSupport/SpaceSupport.h"

/*
 * VoiceLines.cpp
 *
 * The comm lines of the NPCs and the lengths of the voice lines
 * (audio\voices_space_male.ini, voices_space_female.ini,
 * voices_recognizable.ini: the "duration" of each "msg" of a voice), which
 * the comm lines wait for.
 */

namespace
{
	// The length of a voice line.
	struct VoiceLineLength
	{
		unsigned int voice;					// pub::GetVoiceID of the [Voice] nickname
		unsigned int line;					// the "msg" nickname id
		float length;						// "duration", seconds
	};

	// By voice, then line.
	bool VoiceLineLess(const VoiceLineLength& a, const VoiceLineLength& b)
	{
		if (a.voice != b.voice)
		{
			return a.voice < b.voice;
		}
		return a.line < b.line;
	}

	// The lengths of every voices file read, sorted.
	std::vector<VoiceLineLength> voice_lines;
}

int SendNpcComm(SystemInfo*, unsigned int sender, unsigned int receiver, unsigned int* lines, const int& count,
	unsigned int voice, unsigned int name, const Costume* costume, unsigned int text, float delay, bool flag)
{
	return pub::SpaceObj::SendComm(sender, receiver, voice, costume, name, lines, count, text, delay, flag);
}

float GetVoiceLineLength(const unsigned int& voice, const unsigned int& line)
{
	const VoiceLineLength key = { voice, line, 0.0f };
	std::vector<VoiceLineLength>::const_iterator it =
		std::lower_bound(voice_lines.begin(), voice_lines.end(), key, VoiceLineLess);

	if (it != voice_lines.end() && it->line == line && it->voice == voice)
	{
		return it->length;
	}
	return -1.0f;
}

// The table is sorted after each file; its size.
int LoadVoiceLineLengths(INI_Reader& ini)
{
	unsigned int voice = 0;

	while (ini.read_header())
	{
		if (ini.is_header("Voice"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					pub::GetVoiceID(voice, ini.get_value_string());
				}
			}
		}
		else if (ini.is_header("Sound"))
		{
			unsigned int line = 0;
			double duration = -1.0;

			while (ini.read_value())
			{
				if (ini.is_value("msg"))
				{
					line = pub::GetNicknameId(ini.get_value_string());
				}
				else if (ini.is_value("duration"))
				{
					duration = ini.get_value_float(0);
				}
			}
			if (duration != -1.0)
			{
				const VoiceLineLength entry = { voice, line, static_cast<float>(duration) };

				voice_lines.push_back(entry);
			}
		}
	}

	std::sort(voice_lines.begin(), voice_lines.end(), VoiceLineLess);
	return static_cast<int>(voice_lines.size());
}
