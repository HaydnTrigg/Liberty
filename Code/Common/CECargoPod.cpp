#include "Archetype.h"
#include "CECargo.h"
#include "CECargoPod.h"

/*
 * CECargoPod.cpp
 *
 * A pod on a hardpoint that holds one stack of cargo.
 */

// An empty pod, switched on.
CECargoPod::CECargoPod(CEqObj* owner, unsigned short id, const Archetype::CargoPod* archetype, bool temporary) :
	CAttachedEquip(CARGO_POD_TYPE, owner, id, archetype, temporary), cargo(nullptr)
{
	Activate(true);
}

CECargoPod::~CECargoPod()
{
	EmptyPod();
	Destroy();
}

// A pod is worth looting while it holds something.
bool CECargoPod::IsLootable() const
{
	return cargo != nullptr && cargo->GetCount() > 0;
}

void CECargoPod::Destroy()
{
	CAttachedEquip::Destroy();
}

void CECargoPod::FillPod(CECargo* contents)
{
	cargo = contents;
	contents->container = this;
}

void CECargoPod::EmptyPod()
{
	if (cargo != nullptr)
	{
		cargo->container = nullptr;
		cargo = nullptr;
	}
}

const CECargo* CECargoPod::GetContents() const
{
	return cargo;
}

CECargoPod* CECargoPod::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == CARGO_POD_TYPE)
	{
		return static_cast<CECargoPod*>(equip);
	}
	return nullptr;
}

const CECargoPod* CECargoPod::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}
