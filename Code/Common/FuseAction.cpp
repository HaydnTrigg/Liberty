#include <stdlib.h>

#include "FuseAction.h"
#include "INI_Reader.h"

/*
 * FuseAction.cpp
 *
 * The out of line members of FuseAction.
 */

int FuseAction::Load()
{
	return ++loadCount;
}

int FuseAction::UnLoad()
{
	return --loadCount;
}

void FuseAction::CopyArchProperties(const FuseAction& action)
{
	triggerTime = action.triggerTime;
	triggerTimeMax = action.triggerTimeMax;
}

// at_t = time[, max time]
bool FuseAction::ReadFuseActionValue(INI_Reader& ini)
{
	if (!ini.is_value("at_t"))
	{
		return false;
	}

	triggerTime = ini.get_value_float(0);
	if (!ini.is_value_empty(1))
	{
		triggerTimeMax = ini.get_value_float(1);
	}
	return true;
}

// Picks the trigger time between the two at_t values (once: the second
// becomes unset).
float FuseAction::Randomize()
{
	const float high = triggerTimeMax;
	const float low = triggerTime;
	const float fraction = rand() / 32768.0f;

	triggerTimeMax = -1.0f;
	triggerTime = low + fraction * (high - low);
	return triggerTime;
}
