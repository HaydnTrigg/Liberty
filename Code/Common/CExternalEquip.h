#pragma once

#ifndef CEXTERNALEQUIP_H
#define CEXTERNALEQUIP_H

#include <x86math/3dMath.h>

#include "CEquip.h"
#include "CacheString.h"
#include "Common.h"

/*
 * CExternalEquip.h
 *
 * Equipment mounted on a hardpoint of its owner: the name of the parent
 * hardpoint (Connect) and the parent connector (Disconnect resets it to -1).
 */

struct HardpointInfo;

class COMMON_DEC CExternalEquip : public CEquip
{
public:
	virtual bool IsConnected() const;
	virtual bool Connect(const char* hardpoint);

	virtual CacheString GetParentHPName() const
	{
		return parent_hp_name;
	}

	virtual INSTANCE_INDEX GetParentConnector(bool) const;
	virtual bool GetHardPointInfo(HardpointInfo& info) const;
	virtual bool GetVelocity(Vector& velocity) const;
	virtual bool GetCenterOfMass(Vector& center) const;

protected:
	virtual void Disconnect();

public:
	CExternalEquip(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype, bool temporary);
	virtual ~CExternalEquip();

	virtual void Destroy();
	virtual bool GetConnectionPosition(Vector* position, Matrix* orientation) const;
	virtual bool GetEquipDesc(EquipDesc& desc) const;
	virtual bool IsDestroyed() const;
	virtual bool Update(float delta, unsigned int flags);

	static CExternalEquip* cast(CEquip* equip);
	static const CExternalEquip* cast(const CEquip* equip);

protected:
	CacheString parent_hp_name;
	INSTANCE_INDEX parent_connector;
};

#endif // CEXTERNALEQUIP_H
