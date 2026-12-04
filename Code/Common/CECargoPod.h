#pragma once

#ifndef CECARGOPOD_H
#define CECARGOPOD_H

#include "CAttachedEquip.h"
#include "Common.h"

/*
 * CECargoPod.h
 *
 * A pod mounted on a hardpoint that holds one stack of cargo (FillPod /
 * EmptyPod; the cargo points back: CECargo::container).
 */

class CECargo;

namespace Archetype
{
	struct CargoPod;
}

class COMMON_DEC CECargoPod : public CAttachedEquip
{
public:
	CECargoPod(CEqObj* owner, unsigned short id, const Archetype::CargoPod* archetype, bool temporary);
	virtual ~CECargoPod();

	virtual void Destroy();
	void EmptyPod();
	void FillPod(CECargo* cargo);
	const CECargo* GetContents() const;
	virtual bool IsLootable() const;

	static CECargoPod* cast(CEquip* equip);
	static const CECargoPod* cast(const CEquip* equip);

	CECargo* cargo;
};

#endif // CECARGOPOD_H
