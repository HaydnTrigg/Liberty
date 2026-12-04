#pragma once

#ifndef SRVTRACTOR_H
#define SRVTRACTOR_H

#include "ServerEquip.h"

/*
 * SrvTractor.h
 *
 * The server side of a tractor beam: loot that arrived at the ship goes into
 * its hold, as much as there is room for (StarSystem::tractor_in).
 */

struct SrvTractor : public ServerEquip
{
	SrvTractor(CEquip* equip, EqObj* owner) : ServerEquip(equip, owner)
	{
	}

	// INotify
	virtual void notify(Event event, void* data);
};

#endif // SRVTRACTOR_H
