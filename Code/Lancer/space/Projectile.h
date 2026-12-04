#pragma once

#ifndef LANCER_SPACE_PROJECTILE_H
#define LANCER_SPACE_PROJECTILE_H

#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "space/CreateEffect.h"
#include "space/Effect.h"
#include "space/GameObject.h"
#include "space/ObjDB.h"

/*
 * space/Projectile.h
 *
 * The projectiles on the client (Common.dll's CProjectile): the base of the
 * munitions (bullets, missiles), the mines and the countermeasures. A
 * projectile shows its archetype's constant effect (const_effect, after
 * const_effect_delay).
 */

struct Projectile : public Simple
{
	Projectile(unsigned int kind);
	~Projectile();

	// The constant effect, now or after its delay.
	void on_created() override;

	// Each frame: the constant effect's delay.
	void update(float dt) override;

	void hit_by_object(const CollisionInfo& info, unsigned short subObj, GameObject* other, unsigned short otherSubObj) override
	{
	}

	// The constant effect taken off, then GameObject's.
	void explode(const Vector* position) override;

	// Where the constant effect sits.
	virtual Transform get_const_effect_transform();

	// The archetype's constant effect.
	void start_const_effect(const Archetype::CliProj* cli)
	{
		Transform transform = get_const_effect_transform();
		INSTANCE_INDEX index = get_index();
		if (!cli->constEffect.IsEmpty())
		{
			basicEffectFactory.create(EffectArch_Find(cli->constEffect.id), this, index, &transform, &constEffect);
		}
	}

	// Its Common.dll object a frame on: the player's own simulated here, in
	// multiplayer the others' only carried on between the server's updates.
	void update_cobject(float dt);

	// The nebula it is in, looked up once (it does not live long enough to
	// leave one).
	void find_zone_once();

	float constEffectDelay;			// the time until the constant effect starts (-1: started)
	EffectInstance constEffect;
};

#endif // LANCER_SPACE_PROJECTILE_H
