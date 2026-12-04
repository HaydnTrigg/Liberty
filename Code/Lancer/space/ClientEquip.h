#pragma once

#ifndef LANCER_SPACE_CLIENTEQUIP_H
#define LANCER_SPACE_CLIENTEQUIP_H

#include <Common/CEquip.h>
#include <Common/ExplosionArch.h>
#include <Common/INotify.h>

/*
 * space/ClientEquip.h
 *
 * The client side of a piece of equipment: connected to its Common.dll
 * equipment (CEquip::ConnectClientEquip), which tells it its events through
 * INotify; EQUIP_DISCONNECTING disconnects it. The equipped objects make one
 * of the derived classes for each piece of equipment and update them each
 * frame. It keeps the separation explosion of an attached equipment.
 */

struct GameObject;

struct ClientEquip : public INotify
{
	ClientEquip(CEquip* equip, GameObject* owner);
	virtual ~ClientEquip();

	// (EQUIP_DISCONNECTING) disconnected.
	void notify(Event event, void* data) override;

	// Each frame (dt: the frame's seconds); true while it is connected.
	virtual bool update(float dt);

	// The owner is the player's ship and still alive (the player hears of
	// the equipment it loses).
	bool owner_is_living_player() const;

	CEquip* equip;						// null once disconnected
	GameObject* owner;					// the object that carries it
	Archetype::Explosion* explosion;	// an attached equipment's separation explosion (Explosion_AddRef / Release)
};

#endif // LANCER_SPACE_CLIENTEQUIP_H
