#pragma once

#ifndef CECOUNTERMEASUREDROPPER_H
#define CECOUNTERMEASUREDROPPER_H

#include "CELauncher.h"
#include "Common.h"

/*
 * CECounterMeasureDropper.h
 *
 * A launcher of countermeasures (the decoys that divert missiles). Its
 * destructor is implicit.
 */

namespace Archetype
{
	struct CounterMeasure;
	struct CounterMeasureDropper;
}

class COMMON_DEC CECounterMeasureDropper : public CELauncher
{
public:
	CECounterMeasureDropper(CEqObj* owner, unsigned short id, const Archetype::CounterMeasureDropper* archetype, bool temporary);

	const Archetype::CounterMeasure* CounterMeasureArch();
	const Archetype::CounterMeasureDropper* CounterMeasureDropperArch();
	virtual bool Update(float delta, unsigned int flags);

	static CECounterMeasureDropper* cast(CEquip* equip);
	static const CECounterMeasureDropper* cast(const CEquip* equip);
};

#endif // CECOUNTERMEASUREDROPPER_H
