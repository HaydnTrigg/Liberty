#pragma once

#ifndef AMBIENTSCRIPTPROPERTIES_H
#define AMBIENTSCRIPTPROPERTIES_H

#include <string>

#include "Common.h"

/*
 * AmbientScriptProperties.h
 *
 * An ambient script running in a room of a base, as the server keeps it and
 * sends it to the clients (FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT): its key,
 * its room and the script's name.
 */

struct AmbientScriptDescription;

class COMMON_DEC AmbientScriptProperties
{
public:
	unsigned long get_key() const
	{
		return id;
	}

	void init(const AmbientScriptDescription& description);

	unsigned long id = static_cast<unsigned long>(-1);	// the key
	unsigned int room = 0;
	unsigned int type = 0;					// 1 ambient, 2 traffic, 3 once
	bool loop = true;
	std::string name;
};

#endif // AMBIENTSCRIPTPROPERTIES_H
