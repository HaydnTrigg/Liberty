#pragma once

#ifndef DATACONFIG_H
#define DATACONFIG_H

#include "Common.h"

/*
 * DataConfig.h
 *
 * Loads and frees the game data (the archetypes, goods, universe ... of the
 * data ini named) for the server or the client.
 */

namespace Archetype
{
	struct ICliObjFactory;
}

namespace DataConfig
{
	// Told about the progress of startup: progress is called with each
	// [Data] value before it is loaded; non-zero cancels the startup.
	struct ProgressCB
	{
		virtual int progress(const char* value) = 0;
	};

	COMMON_DEC void shutdown();

	// The client hands its object factory; the server none.
	COMMON_DEC int startup(const char* file, Archetype::ICliObjFactory* factory, ProgressCB* progress);
}

#endif // DATACONFIG_H
