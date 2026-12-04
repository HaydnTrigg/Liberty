#include <string.h>

#include <Common/INI_Reader.h>
#include <Common/Universe.h>

#include "ContentInternal.h"

/*
 * VignetteParams.cpp
 *
 * The zones of a system file as the content sees them (SystemZone): when
 * SystemInfo loads a system, a SystemZoneReader reads each zone section into
 * a SystemZone (its nickname, the missions and vignettes it is good for, its
 * population) and the zone's patrol path label (SystemPathLabel). The rest of
 * SystemZone's members follow.
 */

void SystemZoneReader::zone(const unsigned int& id, INI_Reader& ini)
{
	SystemZone info(id, system);
	SystemPathLabel point;

	if (info.read(ini, point, full))
	{
		zones->push_back(info);
		if (points != nullptr && point.zone != 0)
		{
			points->push_back(point);
		}
	}
}

bool SystemZone::read(INI_Reader& ini, SystemPathLabel& point, bool full)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			nickname.id = CreateID(ini.get_value_string());
			if (strstr(ini.get_value_string(), "Tradelane") != nullptr)
			{
				// A trade lane's zone: a box much longer than it is wide.
				ZoneShape shape;
				pub::Zone::GetShape(zone, shape);
				if (shape == ZS_BOX)
				{
					Vector size;
					pub::Zone::GetSize(zone, size);
					if (size.x * 10.0f < size.z && size.y * 10.0f < size.z)
					{
						trade_lane = true;
					}
				}
			}
			else if (strstr(ini.get_value_string(), "vignette") != nullptr)
			{
				lawful_missions = true;
			}
		}
		else if (ini.is_value("path_label"))
		{
			point.zone = zone;
			point.label.id = CreateID(ini.get_value_string(0));
			point.indices.insert(static_cast<unsigned int>(ini.get_value_int(1)));
			for (unsigned int i = 2; !ini.is_value_empty(i); i++)
			{
				point.indices.insert(static_cast<unsigned int>(ini.get_value_int(i)));
			}
		}
		else if (ini.is_value("usage"))
		{
			for (unsigned int i = 0; !ini.is_value_empty(i); i++)
			{
				const char* usage = ini.get_value_string(i);
				if (_stricmp(usage, "trade") == 0)
				{
					point.usage |= 0x10;
				}
				else if (_stricmp(usage, "patrol") == 0)
				{
					point.usage |= 1;
				}
			}
		}
		else if (ini.is_value("mission_eligible"))
		{
			point.mission_eligible = ini.get_value_bool(0);
		}
		else if (ini.is_value("faction"))
		{
			// The "faction" lines of an "encounter": ZonePopulation::read
			// reads them after it.
		}
		else if (ini.is_value("density"))
		{
			population.density = ini.get_value_int(0);
		}
		else if (ini.is_value("repop_time"))
		{
			population.repop_time = ini.get_value_float(0);
			if (population.repop_time <= 0.0f)
			{
				population.repop_time = 1.0f;
			}
		}
		else if (ini.is_value("mission_type"))
		{
			lawful_missions = false;
			for (unsigned int i = 0; !ini.is_value_empty(i); i++)
			{
				const char* type = ini.get_value_string(i);
				if (_stricmp(type, "unlawful") == 0)
				{
					unlawful_missions = true;
				}
				else if (_stricmp(type, "lawful") == 0)
				{
					lawful_missions = true;
				}
			}
			if (!unlawful_missions && !lawful_missions)
			{
				lawful_missions = true;
			}
		}
		else if (ini.is_value("vignette_type"))
		{
			const char* type = ini.get_value_string(0);
			if (_stricmp(type, "field") == 0)
			{
				this->type = 2;
			}
			else if (_stricmp(type, "exclusion") == 0)
			{
				this->type = 4;
			}
			else
			{
				this->type = 1;
			}
		}
		else if (full)
		{
			population.read(ini, system, this);
		}
	}

	if (full)
	{
		unpopulated = !population.populated && point.zone == 0;
	}

	return !unpopulated || point.zone != 0 || lawful_missions || unlawful_missions;
}

const weighted_vector<unsigned int>* SystemZone::get_population() const
{
	const weighted_vector<unsigned int>* table;
	pub::Zone::GetPopulation(zone, table);
	return table;
}

float SystemZone::get_attack_weight() const
{
	if (unpopulated)
	{
		return 0.0f;
	}
	return population.tradelane_attack;
}

bool SystemZone::get_ends(Vector& start, Vector& end)
{
	Vector size;
	pub::Zone::GetSize(zone, size);

	Matrix orientation;
	pub::Zone::GetOrientation(zone, orientation);
	const Transform transform(orientation, pub::Zone::GetPos(zone));

	start = transform.rotate_translate(Vector(0.0f, size.y * 0.5f, 0.0f));
	end = transform.rotate_translate(Vector(0.0f, size.y * -0.5f, 0.0f));
	return true;
}

void SystemZone::set_path(SystemPatrolPath* path)
{
	this->path = path;
}

PatrolPath* SystemZone::get_path() const
{
	return path;
}
