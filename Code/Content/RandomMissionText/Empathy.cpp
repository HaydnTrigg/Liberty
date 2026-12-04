#include <string.h>

#include <algorithm>
#include <map>
#include <vector>

#include <Common/INI_Reader.h>
#include <Server/pub.h>

#include "ContentInternal.h"

/*
 * Empathy.cpp
 *
 * missions\empathy.ini: how the reputation groups feel about a change of a
 * player's reputation towards another group ([RepChangeEffects]
 * "empathy_rate") and how much the events of a random mission change it
 * ("event"). The mission bases' bribes and the random missions apply them.
 */

namespace
{
	// "empathy_rate = group, rate".
	struct EmpathyRate
	{
		bool operator<(const EmpathyRate& other) const
		{
			return rate < other.rate;
		}

		unsigned int group;
		float rate;
	};

	// A [RepChangeEffects] section.
	struct FactionEmpathy
	{
		FactionEmpathy() : events{ 0.0f, 0.0f, 0.0f, 0.0f }
		{
		}

		std::vector<EmpathyRate> rates;		// "empathy_rate", the most negative first
		float events[4];					// "event": GetEmpathyEvent's events
	};

	// The [RepChangeEffects] sections by group.
	std::map<unsigned int, FactionEmpathy> s_empathy;

	// The "event" names, in the order of GetEmpathyEvent's events.
	const NamedValue EMPATHY_EVENTS[] =
	{
		{ "object_destruction", EMPATHY_OBJECT_DESTRUCTION },
		{ "random_mission_success", EMPATHY_SUCCESS },
		{ "random_mission_failure", EMPATHY_FAILURE },
		{ "random_mission_abortion", EMPATHY_ABORTION },
	};

	// Counts the reputation groups.
	struct GroupCounter : public pub::Reputation::Enumerator
	{
		bool process(unsigned int) override
		{
			count++;
			return true;
		}

		int count = 0;
	};

	// The reputation ApplyBribe sets: within -0.9 .. 0.9 (the range of a
	// reputation, -1 .. 1, less 0.1 at each end).
	float ClampReputation(float reputation)
	{
		const double high = 1.0 - 0.1;
		const double low = -1.0 + 0.1;
		const double value = high < reputation ? high : reputation;
		return static_cast<float>(value > low ? value : low);
	}
}

void LoadEmpathy(const char* file)
{
	INI_Reader ini;
	if (!OpenDataIni(file, ini))
	{
		return;
	}

	GroupCounter counter;
	pub::Reputation::EnumerateGroups(counter);

	while (ini.read_header())
	{
		if (!ini.is_header("RepChangeEffects"))
		{
			continue;
		}

		FactionEmpathy entry;
		entry.rates.reserve(counter.count);
		unsigned int group = static_cast<unsigned int>(-1);
		while (ini.read_value())
		{
			if (ini.is_value("empathy_rate"))
			{
				EmpathyRate rate;
				pub::Reputation::GetReputationGroup(rate.group, ini.get_value_string(0));
				rate.rate = ini.get_value_float(1);
				entry.rates.push_back(rate);
			}
			else if (ini.is_value("group"))
			{
				pub::Reputation::GetReputationGroup(group, ini.get_value_string());
			}
			else if (ini.is_value("event"))
			{
				int event;
				if (FindNamedValue(EMPATHY_EVENTS, 4, ini.get_value_string(0), event))
				{
					entry.events[event] = ini.get_value_float(1);
				}
			}
		}

		std::sort(entry.rates.begin(), entry.rates.end());
		s_empathy.insert(std::make_pair(group, entry));
	}
}

void ClearEmpathy()
{
	s_empathy.clear();
}

void ApplyBribe(int rep, float amount, unsigned int group, bool empathy)
{
	if (amount == 0.0f || group == static_cast<unsigned int>(-1))
	{
		return;
	}

	float current = 0.0f;
	pub::Reputation::GetReputation(rep, group, current);
	pub::Reputation::SetReputation(rep, group, ClampReputation(current + amount));

	if (!empathy)
	{
		return;
	}

	std::map<unsigned int, FactionEmpathy>::const_iterator it = s_empathy.find(group);
	if (it == s_empathy.end())
	{
		return;
	}

	for (const EmpathyRate& rate : it->second.rates)
	{
		pub::Reputation::GetReputation(rep, rate.group, current);
		pub::Reputation::SetReputation(rep, rate.group, ClampReputation(amount * rate.rate + current));
	}
}

void GetFactionNames(unsigned int group, unsigned int* names, unsigned int count)
{
	std::map<unsigned int, FactionEmpathy>::const_iterator it = s_empathy.find(group);
	if (it == s_empathy.end())
	{
		return;
	}

	std::vector<EmpathyRate>::const_iterator rate = it->second.rates.begin();
	for (unsigned int i = 0; i < count; i++)
	{
		if (rate == it->second.rates.end() || !(rate->rate < 0.0f))
		{
			names[i] = static_cast<unsigned int>(-1);
		}
		else
		{
			names[i] = rate->group;
			++rate;
		}
	}
}

float GetBribeReputation(int rep, unsigned int group, float target)
{
	float current = 0.0f;
	pub::Reputation::GetReputation(rep, group, current);
	return target - current;
}

float GetEmpathyEvent(unsigned int group, int event)
{
	std::map<unsigned int, FactionEmpathy>::const_iterator it = s_empathy.find(group);
	return it != s_empathy.end() ? it->second.events[event] : 0.0f;
}
