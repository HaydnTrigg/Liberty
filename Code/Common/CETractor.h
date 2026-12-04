#pragma once

#ifndef CETRACTOR_H
#define CETRACTOR_H

#include <vector>

#include <x86math/3dMath.h>

#include "Archetype.h"
#include "CInternalEquip.h"
#include "Common.h"
#include "TractorArm.h"

/*
 * CETractor.h
 *
 * A tractor beam: its arms (TractorArm) pull loot to the ship. The beam's
 * source is in the owner's frame (GetSourcePos composes it with the
 * owner's).
 */

struct CLoot;
struct CShip;

class COMMON_DEC CETractor : public CInternalEquip
{
public:
	CETractor(CShip* owner, unsigned short id, const Archetype::Tractor* archetype, bool temporary);
	virtual ~CETractor();

	TractorFailureCode AddTarget(CLoot* loot);
	int CountActiveArms() const;
	float GetRange() const;
	Vector GetSourcePos() const;
	const TractorArm* GetTractorArm(unsigned int arm) const;

	const std::vector<TractorArm>& GetTractorArms() const
	{
		return arms;
	}

	void RemoveTarget(unsigned int loot);

	const Archetype::Tractor* TractorArch() const
	{
		return static_cast<const Archetype::Tractor*>(archetype);
	}

	virtual bool Update(float delta, unsigned int flags);
	TractorFailureCode VerifyTarget(const CLoot* loot) const;

	static CETractor* cast(CEquip* equip);
	static const CETractor* cast(const CEquip* equip);

protected:
	bool CanSeeTarget(const CLoot* loot) const;

public:
	Transform source;						// the beam's source in the owner's frame
	std::vector<TractorArm> arms;
};

#endif // CETRACTOR_H
