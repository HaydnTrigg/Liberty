#include <map>
#include <string>
#include <vector>

#include <Common/INI_Reader.h>

#include "BaseScripts.h"
#include "SpaceClasses.h"

/*
 * GenericScripts.cpp
 *
 * The generic scripts of the base characters (the GenericScripts sections
 * of scripts\gcs\genericScripts.ini, loaded while BaseSupport lives) by
 * segment, gender and posture, and the scripts a voice must not say (the
 * GCS_Exclusions sections of scripts\GCS\GCSExcl.ini). Script names compare
 * without regard to case.
 */

namespace
{
	// The "set_segment" names, by ScriptSegmentId.
	const char* const SCRIPT_SEGMENT_NAMES[SCRIPT_SEGMENT_COUNT] =
	{
		"FIDGET", "A01aG", "A02aG", "A02cG", "A02dG", "A02eB", "A03aG", "A04aG", "C01aR", "D01aN", "D01bG", "D01cG",
		"D01dG", "D01fG", "D01fGm", "D01hG", "D01kG", "D01kGm", "D02aP", "D02aPm", "D02bP", "D02dP", "D02eP", "D03aN",
		"D04aG", "D04bB", "D05aP", "D05bP", "D06aG", "D07aG", "D07bG", "F01aB", "F01bB", "F01dG", "F01eG", "F01fG",
		"F01jG", "F02aP", "F03aR", "F03bR", "F03cR", "F03dR", "F04aG", "F04dG", "F04fG", "F04gP", "F05aG", "F05bG",
		"F05cG", "F06aP", "F07aP", "F07bP", "F07cP", "F08dR", "F08bR", "F08cR", "F09bP", "F10aR", "F10bR", "F10bRm",
		"W01cG", "W01bB", "W02aF", "W03bB", "W04bP", "W04cP",
	};

	// The generic scripts by segment, gender (0 male) and posture (0
	// standing).
	std::vector<std::string> s_generic_scripts[SCRIPT_SEGMENT_COUNT][2][2];

	// The scripts a voice must not say, by voice id.
	std::map<unsigned int, std::vector<std::string>> s_gcs_exclusions;

	// The segment of a name (SCRIPT_SEGMENT_COUNT: not known).
	int FindScriptSegment(const char* name)
	{
		for (int i = 0; i < SCRIPT_SEGMENT_COUNT; i++)
		{
			if (_stricmp(SCRIPT_SEGMENT_NAMES[i], name) == 0)
			{
				return i;
			}
		}
		return SCRIPT_SEGMENT_COUNT;
	}

	// Whether the voice must not say a script.
	bool IsExcluded(const std::string& script, const std::vector<std::string>& excluded)
	{
		for (const std::string& exclusion : excluded)
		{
			if (_stricmp(script.c_str(), exclusion.c_str()) == 0)
			{
				return true;
			}
		}
		return false;
	}
}

// How close a wandering ship may come to an object.
float g_wander_clearance = 150.0f;

void ClearGenericScripts()
{
	for (int segment = 0; segment < SCRIPT_SEGMENT_COUNT; segment++)
	{
		for (int gender = 0; gender < 2; gender++)
		{
			for (int posture = 0; posture < 2; posture++)
			{
				s_generic_scripts[segment][gender][posture].clear();
			}
		}
	}
}

void LoadGenericScripts(const char* file)
{
	INI_Reader ini;
	if (!OpenDataIni(file, ini))
	{
		return;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("GenericScripts"))
		{
			continue;
		}

		// A script before the section's set_gender, set_posture and
		// set_segment (or with an unknown segment) is ignored: the shipped
		// game stored it outside its list.
		int gender = 2;
		int posture = 2;
		int segment = SCRIPT_SEGMENT_COUNT;

		while (ini.read_value())
		{
			if (ini.is_value("set_gender"))
			{
				gender = _stricmp(ini.get_value_string(), "male") != 0 ? 1 : 0;
			}
			else if (ini.is_value("set_posture"))
			{
				posture = _stricmp(ini.get_value_string(), "stand") != 0 ? 1 : 0;
			}
			else if (ini.is_value("set_segment"))
			{
				segment = FindScriptSegment(ini.get_value_string());
			}
			else if (ini.is_value("script") && gender < 2 && posture < 2 && segment < SCRIPT_SEGMENT_COUNT)
			{
				s_generic_scripts[segment][gender][posture].push_back(ini.get_value_string());
			}
		}
	}
}

const char* GetPosture(int gender, unsigned long posture)
{
	return GetGenericScript(SEGMENT_FIDGET, gender, posture, 0);
}

const char* GetGenericScript(int segment, int gender, unsigned long posture, unsigned int voice)
{
	std::vector<std::string>& scripts = s_generic_scripts[segment][gender != 1 ? 1 : 0][posture != 0 ? 1 : 0];

	std::vector<std::string>::iterator script;
	std::map<unsigned int, std::vector<std::string>>::const_iterator exclusions = s_gcs_exclusions.find(voice);
	if (exclusions != s_gcs_exclusions.end())
	{
		// One of the scripts the voice may say.
		std::vector<std::vector<std::string>::iterator> candidates;
		candidates.reserve(scripts.size());
		for (std::vector<std::string>::iterator it = scripts.begin(); it != scripts.end(); ++it)
		{
			if (!IsExcluded(*it, exclusions->second))
			{
				candidates.push_back(it);
			}
		}

		std::vector<std::vector<std::string>::iterator>::iterator candidate = RandomElement(candidates);
		script = candidate != candidates.end() ? *candidate : scripts.end();
	}
	else
	{
		script = RandomElement(scripts);
	}

	return script != scripts.end() ? script->c_str() : nullptr;
}

void LoadGcsExclusions(const char* file)
{
	s_gcs_exclusions.clear();

	INI_Reader ini;
	if (!OpenDataIni(file, ini))
	{
		return;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("GCS_Exclusions"))
		{
			continue;
		}

		// A script before the section's voice is ignored: the shipped game
		// added it through the map's end.
		std::map<unsigned int, std::vector<std::string>>::iterator exclusions = s_gcs_exclusions.end();
		while (ini.read_value())
		{
			if (ini.is_value("voice"))
			{
				unsigned int voice;
				pub::GetVoiceID(voice, ini.get_value_string());
				exclusions = s_gcs_exclusions.insert(std::make_pair(voice, std::vector<std::string>())).first;
			}
			else if (ini.is_value("script") && exclusions != s_gcs_exclusions.end())
			{
				exclusions->second.push_back(ini.get_value_string());
			}
		}
	}
}
