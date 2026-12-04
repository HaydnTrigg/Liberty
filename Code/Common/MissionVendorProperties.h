#pragma once

#ifndef MISSIONVENDORPROPERTIES_H
#define MISSIONVENDORPROPERTIES_H

#include "Common.h"
#include "FmtStr.h"

/*
 * MissionVendorProperties.h
 *
 * A mission a base's mission vendor offers, as the server keeps it and sends
 * it to the clients (FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER): its key (-1
 * until assigned) and what init copies from the content's description, in its
 * order. The mission type (1 - 6) selects get_icon_texture's icon.
 */

struct MissionVendorOfferDescription;

class COMMON_DEC MissionVendorProperties
{
public:
	const char* get_icon_texture() const;

	unsigned long get_key() const
	{
		return id;
	}

	void init(const MissionVendorOfferDescription& description);

	unsigned long id = static_cast<unsigned long>(-1);	// the key
	unsigned int base = 0;
	unsigned int offerID = 0;				// the player's offer number (MissionResponseMessage::id)
	unsigned int responseType = 0;			// the type of the player's MissionResponse (2: the mission vendor)
	int type = 0;							// the mission type, 1 - 6
	FmtStr text0;
	FmtStr text1;
	FmtStr text2;
	unsigned int reward = 0;				// the credits (0: none)
};

#endif // MISSIONVENDORPROPERTIES_H
