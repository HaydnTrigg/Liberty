#include <map>
#include <vector>

#include "ContentInternal.h"

/*
 * ShipClasses.cpp
 *
 * The ship classes (missions\shipclasses.ini [ShipClass]: a nickname and its
 * members - ship archetypes, or another class whose members it takes) and
 * the mission properties of the ship archetypes (ships\shiparch.ini [Ship]
 * "mission_property": which docking points the ship may use), both read when
 * the content data is loaded.
 */

namespace
{
	// The archetypes of each ship class.
	std::map<unsigned int, VectorSet<unsigned int>> ship_classes;

	// The mission properties of each ship archetype, read once.
	std::map<unsigned int, std::vector<unsigned int>> ship_properties;
	bool ship_properties_read = false;
}

void ClearShipClasses()
{
	ship_classes.clear();
}

VectorSet<unsigned int>* FindShipClass(const unsigned int& ship_class)
{
	std::map<unsigned int, VectorSet<unsigned int>>::iterator it = ship_classes.find(ship_class);
	if (it != ship_classes.end())
	{
		return &it->second;
	}
	return nullptr;
}

// The ship class whose archetypes are exactly 'archs', in the same order
// (false if there is none).
bool PickShipClass(ID_String& ship_class, const std::vector<unsigned int>& archs)
{
	for (std::map<unsigned int, VectorSet<unsigned int>>::const_iterator it = ship_classes.begin();
		it != ship_classes.end(); ++it)
	{
		if (it->second == archs)
		{
			ship_class.id = it->first;
			return true;
		}
	}
	return false;
}

// A member that is a class read before adds that class's archetypes; the
// first class of a nickname wins.
void LoadShipClasses(INI_Reader& ini)
{
	while (ini.read_header())
	{
		if (!ini.is_header("ShipClass"))
		{
			continue;
		}

		VectorSet<unsigned int> members;
		ID_String nickname;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				nickname.id = CreateID(ini.get_value_string());
			}
			else if (ini.is_value("member"))
			{
				const unsigned int member = CreateID(ini.get_value_string());
				const VectorSet<unsigned int>* member_class = FindShipClass(member);
				if (member_class != nullptr)
				{
					members.insert(member_class->begin(), member_class->end());
				}
				else
				{
					members.insert(member);
				}
			}
		}
		ship_classes.insert(std::map<unsigned int, VectorSet<unsigned int>>::value_type(nickname.id, members));
	}
}

// The mission properties of each [Ship] (only the first time it is called):
// can_use_berths, can_use_med_moors, can_use_large_moors, as the ship classes
// of those names.
void LoadShipProperties(INI_Reader& ini)
{
	if (ship_properties_read)
	{
		return;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("Ship"))
		{
			continue;
		}

		VectorSet<unsigned int> classes;
		unsigned int archetype = 0;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				pub::GetShipID(archetype, ini.get_value_string());
			}
			else if (ini.is_value("mission_property"))
			{
				const char* property = ini.get_value_string();
				if (_stricmp(property, "can_use_berths") == 0)
				{
					classes.insert(SHIPCLASS_CAN_USE_BERTHS);
				}
				else if (_stricmp(property, "can_use_med_moors") == 0)
				{
					classes.insert(SHIPCLASS_CAN_USE_MEDIUM_MOORS);
				}
				else if (_stricmp(property, "can_use_large_moors") == 0)
				{
					classes.insert(SHIPCLASS_CAN_USE_LARGE_MOORS);
				}
			}
		}
		ship_properties.insert(std::map<unsigned int, std::vector<unsigned int>>::value_type(archetype, classes));
	}

	ship_properties_read = true;
}

bool GetShipClasses(unsigned int ship_arch, VectorSet<unsigned int>& classes)
{
	std::map<unsigned int, std::vector<unsigned int>>::const_iterator it = ship_properties.find(ship_arch);
	if (it == ship_properties.end())
	{
		return false;
	}
	for (unsigned int ship_class : it->second)
	{
		classes.insert(ship_class);
	}
	return true;
}
