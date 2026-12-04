#include <ctype.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "Common.h"
#include "CommonInternal.h"
#include "SetpointProperties.h"

/*
 * SetpointProperties.cpp
 *
 * A setpoint marker's name is "Zs/<occupancy>/<name>/<zone>/<segment>/
 * <posture>" (any case): the prefix Zs or Zg (Zs marks a special relocation
 * marker, which may have any posture), the occupancy (pc 1, npc 0, none -1,
 * rpc 2), the name, the zone number, the segment (upper case) and the
 * posture (stand 0, sitlow 1, sithigh 2, anything else 3).
 */

SetpointProperties::SetpointProperties()
{
	clear();
}

void SetpointProperties::clear()
{
	valid = false;
	special = false;
	occupancy = -1;
	role.clear();
	zone = -1;
	segment[0] = '\0';
	posture = -1;
}

// A segment of 16 characters or more is cut to 15.
void SetpointProperties::set_segment(const char* text)
{
	strncpy(segment, text, sizeof(segment) - 1);
	segment[sizeof(segment) - 1] = '\0';
	const size_t length = strlen(segment);
	for (size_t i = 0; i < length; i++)
	{
		segment[i] = static_cast<char>(toupper(static_cast<unsigned char>(segment[i])));
	}
}

// 'valid' is false for a name that is not a setpoint's or that has parts
// missing.
void SetpointProperties::extract_from_name(const char* name)
{
	char* copy = nullptr;
	malloc_strcpy(&copy, name);
	const size_t length = strlen(copy);
	for (size_t i = 0; i < length; i++)
	{
		copy[i] = static_cast<char>(tolower(static_cast<unsigned char>(copy[i])));
	}

	const char* const prefix = strtok(copy, "/");
	const char* const occupancy_part = strtok(nullptr, "/");
	const char* const part = strtok(nullptr, "/");
	const char* const number = strtok(nullptr, "/");
	const char* const segment_part = strtok(nullptr, "/");
	const char* posture_part = strtok(nullptr, "/");

	if (prefix == nullptr || (strcmp(prefix, "zs") != 0 && strcmp(prefix, "zg") != 0))
	{
		valid = false;
		malloc_strfree(&copy);
		return;
	}
	if (posture_part == nullptr)
	{
		posture_part = "";
	}
	if (occupancy_part == nullptr || part == nullptr || number == nullptr || segment_part == nullptr)
	{
		COMMON_ERROR("setpoint name %s does not match naming convention\n", name);
		valid = false;
		malloc_strfree(&copy);
		return;
	}
	valid = true;

	special = strcmp(prefix, "zs") == 0;

	if (strcmp(occupancy_part, "pc") == 0)
	{
		occupancy = 1;
	}
	else if (strcmp(occupancy_part, "npc") == 0)
	{
		occupancy = 0;
	}
	else if (strcmp(occupancy_part, "none") == 0)
	{
		occupancy = -1;
	}
	else if (strcmp(occupancy_part, "rpc") == 0)
	{
		occupancy = 2;
	}
	else
	{
		COMMON_ERROR("setpoint character type %s (of %s) is not pc, npc, none, or rpc\n", occupancy_part, name);
	}

	role = part;
	char* end = nullptr;
	zone = strtol(number, &end, 10);
	if (end != nullptr && *end != '\0')
	{
		COMMON_ERROR("setpoint zone number %s (of %s) is not a number\n", number, name);
	}
	set_segment(segment_part);

	if (strcmp(posture_part, "stand") == 0)
	{
		posture = 0;
	}
	else if (strcmp(posture_part, "sitlow") == 0)
	{
		posture = 1;
	}
	else if (strcmp(posture_part, "sithigh") == 0)
	{
		posture = 2;
	}
	else
	{
		if (!special)
		{
			COMMON_ERROR("invalid posture %s in setpoint marker %s - if this is a special relocation marker, mark it with Zs\n",
				posture_part, name);
		}
		posture = 3;
	}
	malloc_strfree(&copy);
}

// The name the properties form ("Zs/npc/<name>/01/<SEGMENT>/stand"), in a
// static buffer; null when they are not valid.
const char* SetpointProperties::combine_to_name() const
{
	static char buffer[0x400];
	if (!valid)
	{
		return nullptr;
	}

	strcpy(buffer, special ? "Zs/" : "Zg/");

	switch (occupancy)
	{
	case 1:
		strcat(buffer, "pc/");
		break;
	case 2:
		strcat(buffer, "rpc/");
		break;
	case 0:
		strcat(buffer, "npc/");
		break;
	default:
		COMMON_ERROR("%s", "Invalid occupancy value for setpoint\n");
		break;
	}

	char number[64];
	strcat(buffer, role.c_str());
	strcat(buffer, "/");
	sprintf(number, "%02d/", zone);
	strcat(buffer, number);
	strcat(buffer, segment);
	strcat(buffer, "/");

	switch (posture)
	{
	case 0:
		strcat(buffer, "stand");
		break;
	case 1:
		strcat(buffer, "sitlow");
		break;
	case 2:
		strcat(buffer, "sithigh");
		break;
	case 3:
		strcat(buffer, "special");
		break;
	default:
		COMMON_ERROR("%s", "Invalid posture value for setpoint\n");
		break;
	}
	return buffer;
}
