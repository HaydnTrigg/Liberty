#pragma once

#ifndef NEWSBROADCASTPROPERTIES_H
#define NEWSBROADCASTPROPERTIES_H

#include <string>

#include "Common.h"
#include "FmtStr.h"

/*
 * NewsBroadcastProperties.h
 *
 * A news item of a base, as the server keeps it and sends it to the clients
 * (FLPACKET_SERVER_GFUPDATENEWSBROADCAST): its key and what init copies
 * from the content's description.
 */

struct NewsBroadcastDescription;

class COMMON_DEC NewsBroadcastProperties
{
public:
	unsigned long get_key() const
	{
		return id;
	}

	const char* get_logo_texture() const;
	void init(const NewsBroadcastDescription& description);

	unsigned long id = static_cast<unsigned long>(-1);	// the key
	unsigned int base = 0;
	bool breaking = false;
	bool autoselect = false;
	int icon = 0;
	FmtStr category;
	FmtStr headline;
	FmtStr text;
	std::string logo;						// empty: none
	unsigned int audio = 0;					// CreateID of the description's audio
};

#endif // NEWSBROADCASTPROPERTIES_H
