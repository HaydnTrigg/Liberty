#pragma once

#ifndef SRVTHRUSTER_H
#define SRVTHRUSTER_H

#include "ServerEquip.h"

/*
 * SrvThruster.h
 *
 * The server side of a thruster: an AI ship's thrusters go off when there is
 * not enough power.
 */

struct SrvThruster : public ServerEquip
{
	SrvThruster(CEquip* equip, EqObj* owner) : ServerEquip(equip, owner)
	{
	}

	// INotify
	virtual void notify(Event event, void* data);
};

#endif // SRVTHRUSTER_H
