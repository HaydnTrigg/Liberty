#pragma once

#ifndef CONTINUALANIMHANDLE_H
#define CONTINUALANIMHANDLE_H

#include <DALib/DALib.h>
#include <EngBase/IAnim.h>

#include "Common.h"

/*
 * ContinualAnimHandle.h
 *
 * An animation script instance of the engine (DALib::Anim) that an object
 * owns: when the handle goes away the script is stopped and released (-1:
 * none). A solar's continual animations, a system gate's and a ship's bay
 * animation are ones.
 */

struct ContinualAnimHandle
{
	ContinualAnimHandle() : handle(-1)
	{
	}

	~ContinualAnimHandle()
	{
		if (handle != -1)
		{
			DALib::Anim->script_stop(handle);
			DALib::Anim->release_script_inst(handle);
			handle = -1;
		}
	}

	int handle;
};

#endif // CONTINUALANIMHANDLE_H
