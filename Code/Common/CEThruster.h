#pragma once

#ifndef CETHRUSTER_H
#define CETHRUSTER_H

#include "Archetype.h"
#include "CAttachedEquip.h"
#include "CPhysControllerEquip.h"
#include "Common.h"

/*
 * CEThruster.h
 *
 * A thruster: attached equipment that pushes its owner while it is on (its
 * controller part, a private CPhysControllerEquip at +0x4C).
 */

class COMMON_DEC CEThruster : public CAttachedEquip, private CPhysControllerEquip
{
public:
	CEThruster(CEqObj* owner, unsigned short id, const Archetype::Thruster* archetype, bool temporary);
	virtual ~CEThruster();

	virtual bool Activate(bool on);
	bool CouldThrust() const;
	virtual bool DisableController();
	virtual bool EnableController();
	float GetPowerDraw() const;
	float GetThrust() const;
	virtual bool IsControllerEnabled() const;

	const Archetype::Thruster* ThrusterArch() const
	{
		return static_cast<const Archetype::Thruster*>(archetype);
	}

	static CEThruster* cast(CEquip* equip);
	static const CEThruster* cast(const CEquip* equip);

protected:
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

public:
	bool couldThrust;						// CouldThrust
};

#endif // CETHRUSTER_H
