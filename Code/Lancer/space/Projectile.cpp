#include <Common/CObject.h>
#include <Common/CProjectile.h>
#include <Common/Common.h>
#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "space/Projectile.h"
#include "space/Space.h"
#include "space/StarSys.h"

/*
 * space/Projectile.cpp
 *
 * The projectiles on the client (space/Projectile.h): the constant effect
 * of their archetype (CliProj's const_effect, after const_effect_delay),
 * taken off when the projectile goes; and what the mines, countermeasures
 * and missiles share: their Common.dll object's update and their nebula.
 */

Projectile::Projectile(unsigned int kind) : Simple(kind), constEffectDelay(-1.0f)
{
}

Projectile::~Projectile()
{
	constEffect.release();
}

void Projectile::on_created()
{
	GameObject::on_created();

	const Archetype::CliProj* cli = static_cast<const Archetype::CliProj*>(CProjectile::cast(CBase::cobject())->archetype->cliObj);
	if (!cli->constEffect.IsEmpty())
	{
		if (cli->constEffectDelay == 0.0f)
		{
			start_const_effect(cli);
		}
		else
		{
			constEffectDelay = cli->constEffectDelay;
		}
	}
}

void Projectile::update(float dt)
{
	if (is_vanished())
	{
		return;
	}

	GameObject::update(dt);
	if (constEffectDelay >= 0.0f)
	{
		constEffectDelay -= dt;
		if (constEffectDelay <= 0.0f)
		{
			constEffectDelay = -1.0f;
			start_const_effect(static_cast<const Archetype::CliProj*>(CProjectile::cast(CBase::cobject())->archetype->cliObj));
		}
	}
}

void Projectile::explode(const Vector* position)
{
	effects.remove(constEffect);
	GameObject::explode(position);
}

// The projectile's own frame.
Transform Projectile::get_const_effect_transform()
{
	return Transform();
}

void Projectile::update_cobject(float dt)
{
	if (owner_player() == Space_GetClientID())
	{
		CBase::cobject()->update(dt, CObject::UPDATE_DEFAULT);
	}
	else if (!SinglePlayer())
	{
		CBase::cobject()->update(dt, CObject::UPDATE_DUMB);
	}
}

void Projectile::find_zone_once()
{
	if (zoneTimer == 0.0f)
	{
		zone = StarSys_FindZone(get_position(), &zoneImmersion, nullptr);
		zoneTimer = 1.0f;
	}
}
