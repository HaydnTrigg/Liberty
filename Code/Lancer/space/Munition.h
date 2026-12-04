#pragma once

#ifndef LANCER_SPACE_MUNITION_H
#define LANCER_SPACE_MUNITION_H

#include <Common/CBeam.h>
#include <Common/CObject.h>
#include <Common/CProjectile.h>
#include <Common/ObjectType.h>
#include <Common/IObjRW.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "space/Effect.h"
#include "space/Projectile.h"

/*
 * space/Munition.h
 *
 * The munitions on the client: the bullets of the guns (Beam, Common.dll's
 * CBeam; the guns launch them, space/CliLauncher.h) and the guided missiles
 * (Guided, CGuided; made for the server's CREATEGUIDED).
 */

struct Munition : public Projectile
{
	Munition(unsigned int kind) : Projectile(kind)
	{
	}

	void collide(const CollisionInfo& info, unsigned short subObj, GameObject* other, unsigned short otherSubObj) override;
};

// A gun's bullet: its trail and its hit's beam effect.
struct Beam : public Munition
{
	Beam() : Munition(OBJDB_BEAM), hitEffect(nullptr)
	{
	}

	~Beam();

	void make_cobject(Archetype::Root* arch) override;
	bool find_cobject(const unsigned int& id) override;
	void update(float dt) override;
	void collide(const CollisionInfo& info, unsigned short subObj, GameObject* other, unsigned short otherSubObj) override;

	// Nothing.
	void hit_by_munition(const CollisionInfo& info, unsigned short subObj, GameObject* munition) override;

	void hit_object(const CollisionInfo& info, unsigned short subObj, GameObject* other, unsigned short otherSubObj) override;

	unsigned int get_object_type() override
	{
		return OBJ_BULLET;
	}

	// Launched: its trail and its beam (player: the player's own shot).
	void start(const Vector& velocity, bool player);

	// The Common.dll object.
	CBeam* cbeam()
	{
		return CBeam::cast(this);
	}

	EffectInstance trail;
	BeamEffect* hitEffect;
};

// A guided missile.
struct Guided : public Munition
{
	Guided() : Munition(OBJDB_GUIDED)
	{
	}

	void make_cobject(Archetype::Root* arch) override;
	bool find_cobject(const unsigned int& id) override;
	void update(float dt) override;
	void hit_by_munition(const CollisionInfo& info, unsigned short subObj, GameObject* munition) override;
	void hit_object(const CollisionInfo& info, unsigned short subObj, GameObject* other, unsigned short otherSubObj) override;
	void explode(const Vector* position) override;
	void update_zone(float dt) override;
	Transform get_const_effect_transform() override;
	int set_target(IObjRW* target, unsigned short subObj, int client) override;

	unsigned int get_object_type() override
	{
		return OBJ_GUIDED;
	}

	// Its archetype's client object.
	const Archetype::CliMunition* cliarch()
	{
		return static_cast<const Archetype::CliMunition*>(CProjectile::cast(CBase::cobject())->archetype->cliObj);
	}

	// Its model's DA archetype.
	ARCHETYPE_INDEX engine_index()
	{
		return CBase::cobject()->get_archetype()->engineIndex;
	}
};

#endif // LANCER_SPACE_MUNITION_H
