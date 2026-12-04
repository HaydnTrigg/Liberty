#pragma once

#ifndef CESHIELDGENERATOR_H
#define CESHIELDGENERATOR_H

#include "CAttachedEquip.h"
#include "Common.h"

/*
 * CEShieldGenerator.h
 *
 * A shield generator: it feeds the shield it is linked to (LinkShield /
 * UnLinkShield; CEShield::AddGen / RemGen).
 */

class CEShield;

namespace Archetype
{
	struct ShieldGenerator;
}

class COMMON_DEC CEShieldGenerator : public CAttachedEquip
{
public:
	CEShieldGenerator(CEqObj* owner, unsigned short id, const Archetype::ShieldGenerator* archetype, bool temporary);
	virtual ~CEShieldGenerator();

	virtual void Destroy();
	virtual bool IsFunctioning() const;

	bool IsLinked() const
	{
		return shield != nullptr;
	}

	void LinkShield(CEShield* shield);
	const Archetype::ShieldGenerator* ShieldGenArch() const;
	void UnLinkShield();
	virtual bool Update(float delta, unsigned int flags);

	static CEShieldGenerator* cast(CEquip* equip);
	static const CEShieldGenerator* cast(const CEquip* equip);

	CEShield* shield;						// the shield it feeds
	unsigned int unknown50;
	double lastUpdate;						// the clock when last updated
};

#endif // CESHIELDGENERATOR_H
