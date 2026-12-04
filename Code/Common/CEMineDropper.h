#pragma once

#ifndef CEMINEDROPPER_H
#define CEMINEDROPPER_H

#include "CELauncher.h"
#include "Common.h"

/*
 * CEMineDropper.h
 *
 * A launcher of mines. Its destructor is implicit.
 */

namespace Archetype
{
	struct Mine;
	struct MineDropper;
}

class COMMON_DEC CEMineDropper : public CELauncher
{
public:
	CEMineDropper(CEqObj* owner, unsigned short id, const Archetype::MineDropper* archetype, bool temporary);

	const Archetype::Mine* MineArch();
	const Archetype::MineDropper* MineDropperArch();

	static CEMineDropper* cast(CEquip* equip);
	static const CEMineDropper* cast(const CEquip* equip);

protected:
	virtual FireResult CanFire(const Vector& target) const;
};

#endif // CEMINEDROPPER_H
