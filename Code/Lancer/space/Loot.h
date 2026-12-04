#pragma once

#ifndef LANCER_SPACE_LOOT_H
#define LANCER_SPACE_LOOT_H

#include "space/GameObject.h"

/*
 * space/Loot.h
 *
 * The client's loot (space/Loot.cpp; ObjDB's kind 7, its Common.dll object a
 * CLoot; CREATELOOT makes them): its Common.dll object made or found, the
 * player's own simulated, the others' (multiplayer) left to the server, whose
 * damage reports set the crate's hit points or its contents' (a unit lost
 * when they run out). The archetype's tractored explosion goes off when the
 * loot is tractored in.
 */

struct Loot : public Simple
{
	Loot();
	~Loot();

	void make_cobject(Archetype::Root* arch) override;
	bool find_cobject(const unsigned int& id) override;
	void on_created() override;
	void update(float dt) override;
	void apply_damage(const DamageList* damage) override;
	void destroy(DestroyType type) override;

	Archetype::Explosion* tractoredExplosion;
};

#endif // LANCER_SPACE_LOOT_H
