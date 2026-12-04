#pragma once

#ifndef ANIMDB_H
#define ANIMDB_H

#include <DACOM/DACOM.h>

#include "Common.h"

/*
 * AnimDB.h
 *
 * Common.dll's database of the animations of objects in space: the engine's
 * animation scripts (by handle) and channels the game moves itself. The
 * server and the client run it once per frame (Update).
 */

namespace AnimDB
{
	// A channel the game moves itself (a turret joint). Add hands one to
	// AnimDB until Rem; Update calls Update(dt) on it and then updates the
	// engine instance it moves.
	struct DACOM_NO_VTABLE VChannel
	{
		virtual void Update(float delta) = 0;
		// The engine instance it moves.
		virtual INSTANCE_INDEX GetInstance() const = 0;
	};

	COMMON_DEC void Add(int script);
	COMMON_DEC void Add(VChannel* channel);
	COMMON_DEC unsigned int Count();
	COMMON_DEC void Rem(int script);
	COMMON_DEC void Rem(const VChannel* channel);
	COMMON_DEC void Shutdown();
	COMMON_DEC void Update(float delta);
}

#endif // ANIMDB_H
