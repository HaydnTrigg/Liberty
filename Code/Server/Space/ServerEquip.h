#pragma once

#ifndef SERVEREQUIP_H
#define SERVEREQUIP_H

#include <Common/INotify.h>

/*
 * ServerEquip.h
 *
 * The server side of a piece of equipment of an EqObj: the CEquip tells it
 * about events through INotify (CEquip::ConnectServerEquip), the object
 * updates it once a frame. The plain one only notices the equipment going
 * away; the kinds that do more derive from it (SrvGun, SrvTractor, ...;
 * EqObj::create_server_equip makes them).
 */

class CEquip;
struct EqObj;

struct ServerEquip : public INotify
{
	ServerEquip(CEquip* equip, EqObj* owner);
	virtual ~ServerEquip();

	// INotify
	virtual void notify(Event event, void* data);

	// Once a frame; false once the equipment is gone.
	virtual bool update(float delta);

	CEquip* equip;							// null once the equipment went away
	EqObj* owner;
};

#endif // SERVEREQUIP_H
