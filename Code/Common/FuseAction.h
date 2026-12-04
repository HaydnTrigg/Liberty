#pragma once

#ifndef FUSEACTION_H
#define FUSEACTION_H

#include <algorithm>
#include <vector>

#include "Common.h"

/*
 * FuseAction.h
 *
 * One action of a fuse (Fuse): something that happens at a point of the
 * fuse's time line (at_t; a second value makes Randomize pick the time
 * between the two) to the objects the fuse burns on. The server and the
 * client derive their actions from it (Clone and Read are theirs); the base
 * keeps the sub-objects it was triggered for. The copy constructor and
 * operator= are the implicit ones.
 */

class INI_Reader;

class COMMON_DEC FuseAction
{
public:
	FuseAction() : triggerTime(-1.0f), triggerTimeMax(-1.0f), loadCount(0), triggered(false)
	{
	}

	virtual ~FuseAction()
	{
	}

	// A copy of the action.
	virtual FuseAction* Clone() const = 0;
	// Reads the action's values.
	virtual bool Read(INI_Reader& ini) = 0;
	virtual int Load();
	virtual int UnLoad();

	// (Overloads take the vtable slots in reverse order of declaration.)
	virtual bool IsTriggered() const
	{
		return triggered;
	}

	virtual bool IsTriggered(unsigned short subObj) const;
	virtual void Trigger(unsigned int id, unsigned short subObj);
	virtual void UnTrigger(unsigned short subObj);

	virtual bool ShouldRandomize() const
	{
		return triggerTimeMax != -1.0f;
	}

	virtual float Randomize();

protected:
	virtual void CopyArchProperties(const FuseAction& action);

public:
	float GetTriggerTime() const
	{
		return triggerTime;
	}

protected:
	bool ReadFuseActionValue(INI_Reader& ini);

	float triggerTime;						// at_t (the first value)
	float triggerTimeMax;					// at_t (the second value; -1: none)
	int loadCount;							// Load / UnLoad
	bool triggered;
	std::vector<unsigned short> triggeredSubObjs;
};

inline bool FuseAction::IsTriggered(unsigned short subObj) const
{
	if (!triggered)
	{
		return false;
	}
	return std::find(triggeredSubObjs.begin(), triggeredSubObjs.end(), subObj) != triggeredSubObjs.end();
}

inline void FuseAction::Trigger(unsigned int, unsigned short subObj)
{
	triggered = true;
	if (std::find(triggeredSubObjs.begin(), triggeredSubObjs.end(), subObj) == triggeredSubObjs.end())
	{
		triggeredSubObjs.push_back(subObj);
	}
}

inline void FuseAction::UnTrigger(unsigned short subObj)
{
	auto it = std::find(triggeredSubObjs.begin(), triggeredSubObjs.end(), subObj);
	if (it != triggeredSubObjs.end())
	{
		triggeredSubObjs.erase(it);
	}
}

#endif // FUSEACTION_H
