#include <Common/CBeam.h>
#include <Common/CGuided.h>
#include <Common/CObject.h>
#include <Common/CProjectile.h>
#include <Common/CSimple.h>
#include <Common/Common.h>
#include <Common/SubObjectID.h>
#include <DALib/DALib.h>
#include <EngBase/IHardpoint.h>
#include <RendComp/IRenderComponent.h>
#include <RendComp/IRenderer.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>
#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/VisEffectArch.h"
#include "network/ServerConnect.h"
#include "nn/Player.h"
#include "space/Munition.h"
#include "space/Space.h"

/*
 * space/Munition.cpp
 *
 * The munitions on the client (space/Munition.h). A collision is heard by
 * the object hit first, then by the munition; the hits the munition makes
 * go to the server (in multiplayer only those of this client's own shots).
 *
 * A Beam (a gun's bullet, launched by space/CliLauncher.cpp's CliGun) shows
 * its archetype's const_effect as a beam effect along its way, and stops at
 * its first collision. A Guided (a missile) is simulated here when it is the
 * player's own; when it goes its constant effect stays where it was.
 */

namespace
{
	// The hit of a munition to the server.
	void ReportHit(CProjectile* projectile, const CollisionInfo& info, GameObject* other, unsigned short other_sub_obj)
	{
		SSPMunitionCollisionInfo hit;
		hit.unknown04 = projectile->owner;
		hit.unknown00 = projectile->archetype->archID.id;
		hit.unknown08 = other->get_id();
		hit.unknown0C = other_sub_obj;
		hit.pos = info.position;
		g_pServer->SPMunitionCollision(hit, clientID);
	}
}

// The object hit hears it first.
void Munition::collide(const CollisionInfo& info, unsigned short subObj, GameObject* other, unsigned short otherSubObj)
{
	other->hit_by_munition(info, otherSubObj, this);
	hit_object(info, subObj, other, otherSubObj);
}

// ---- Beam ------------------------------------------------------------------

Beam::~Beam()
{
	trail.release();
	if (hitEffect)
	{
		hitEffect->release();
		hitEffect = nullptr;
	}
}

void Beam::make_cobject(Archetype::Root* arch)
{
	create_cobject(CObject::CBEAM_OBJECT, arch);
	CBeam::cast(CBase::cobject())->open(arch);
}

// A bullet is never looked up by id.
bool Beam::find_cobject(const unsigned int& id)
{
	return false;
}

// Launched: with its archetype's const_effect it gets a beam effect for its
// trail (the player's own shot facing along the velocity in the bullet's own
// frame), started at the bullet's speed, and the trail among its effects.
void Beam::start(const Vector& velocity, bool player)
{
	const Archetype::CliMunition* cli = static_cast<const Archetype::CliMunition*>(CProjectile::cast(CBase::cobject())->archetype->cliObj);
	if (cli)
	{
		Matrix orientation;
		if (player)
		{
			Matrix look = LookMatrix(velocity);
			orientation = CBeam::cast(CBase::cobject())->get_orientation().get_transpose() * look;
		}
		else
		{
			orientation.set_identity();
		}
		Transform transform(orientation, Vector(0.0f, 0.0f, 0.0f));

		// No trail without a const_effect, or with one missing from effects.ini.
		EffectArch* arch = cli->constEffect.IsEmpty() ? nullptr : EffectArch_Find(cli->constEffect.id);
		if (arch)
		{
			if (arch->vis_beam && *arch->vis_beam->nickname.value)
			{
				hitEffect = new BeamEffect(0);
				hitEffect->playerShot = player;
				trail.effect = hitEffect;
				trail.effect->addref();
			}
			trail.attach(this, get_index(), transform);
			if (trail.effect)
			{
				if (trail.effect->start_effect(arch))
				{
					hitEffect->set_speed(CBeam::cast(CBase::cobject())->get_velocity().magnitude());
				}
				else
				{
					trail.effect->release();
					trail.effect = nullptr;
				}
			}
			effects.add(trail);
		}
	}
	Projectile::on_created();
}

// It goes when its time has run out.
void Beam::update(float dt)
{
	Projectile::update(dt);
	CProjectile::cast(CBase::cobject())->update(dt, CObject::UPDATE_DEFAULT);
	if (!is_fused() && !CProjectile::cast(CBase::cobject())->is_alive())
	{
		set_vanished(true);
	}
}

// A collision stops it (the object hit hears it first); its beam effect is
// told whom it hit.
void Beam::collide(const CollisionInfo& info, unsigned short subObj, GameObject* other, unsigned short otherSubObj)
{
	if (is_fused())
	{
		return;
	}

	other->hit_by_munition(info, otherSubObj, this);
	hit_object(info, subObj, other, otherSubObj);
	bool player = other == Space_GetPlayer();
	CBeam::cast(CBase::cobject())->set_velocity(Vector(0.0f, 0.0f, 0.0f));
	if (hitEffect)
	{
		hitEffect->set_hit(true, player);
		hitEffect->release();
		hitEffect = nullptr;
	}
	effects.remove(trail);
	Projectile::explode(&info.position);
}

void Beam::hit_by_munition(const CollisionInfo& info, unsigned short subObj, GameObject* munition)
{
}

// Its hit goes to the server - in multiplayer only the player's own bullets'.
void Beam::hit_object(const CollisionInfo& info, unsigned short subObj, GameObject* other, unsigned short otherSubObj)
{
	CProjectile* projectile = CProjectile::cast(CBase::cobject());
	if (SinglePlayer() || projectile->owner == playerShip)
	{
		ReportHit(projectile, info, other, otherSubObj);
	}
}

// ---- Guided ----------------------------------------------------------------

void Guided::make_cobject(Archetype::Root* arch)
{
	create_cobject(CObject::CGUIDED_OBJECT, arch);
	CGuided::cast(CBase::cobject())->open(arch);
}

bool Guided::find_cobject(const unsigned int& id)
{
	CBase::cobject(CObject::Find(id, CObject::CGUIDED_OBJECT));
	advise(true);
	return CBase::cobject() != nullptr;
}

void Guided::update(float dt)
{
	Projectile::update(dt);
	update_cobject(dt);
}

// Only bullets hit it.
void Guided::hit_by_munition(const CollisionInfo& info, unsigned short subObj, GameObject* munition)
{
	if (munition && CBeam::cast(munition))
	{
		GameObject::hit_by_munition(info, subObj, munition);
	}
}

// Its hit goes to the server - in multiplayer only a hit on an object of this
// client.
void Guided::hit_object(const CollisionInfo& info, unsigned short subObj, GameObject* other, unsigned short otherSubObj)
{
	if (SinglePlayer() || other->owner_player() == clientID)
	{
		ReportHit(CProjectile::cast(CBase::cobject()), info, other, otherSubObj);
	}
}

// Its constant effect stays where it is.
void Guided::explode(const Vector* position)
{
	if (constEffect.effect)
	{
		constEffect.effect->attach(nullptr, -1, get_transform());
	}
	Projectile::explode(position);
}

void Guided::update_zone(float dt)
{
	find_zone_once();
}

// At the trail hardpoint; without one (none named, or not found: an error) at
// the back of its model's box.
Transform Guided::get_const_effect_transform()
{
	Transform t;
	bool found = false;
	if (*cliarch()->hpTrailParent.value)
	{
		INSTANCE_INDEX index = -1;
		HardpointInfo info;
		if (FindHardpoint_PS(get_index(), cliarch()->hpTrailParent, index, info))
		{
			t.set_position(info.point);
			t.set_orientation(info.orientation);
			found = true;
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s: Missing HP_trail_parent(%s).", __FILE__,
				__LINE__, CBase::cobject()->get_archetype()->archID.get_string(), static_cast<const char*>(cliarch()->hpTrailParent));
		}
	}
	if (!found)
	{
		float box[6];
		if (DALib::Renderer->get_archetype_bounding_box(engine_index(), 1.0f, box))
		{
			Vector center;
			if (DALib::Renderer->get_archetype_centroid(engine_index(), 1.0f, center))
			{
				t.translation = Vector(center.x, center.y, box[BBOX_MAX_Z]);
			}
		}
	}
	return t;
}

// (IObjAffect) The missile's target: only a seeking munition takes one (else
// -3: not supported). A request of another client is ignored in single
// player; the server hears this client's own.
int Guided::set_target(IObjRW* target, unsigned short subObj, int client)
{
	CGuided* guided = CGuided::cast(CBase::cobject());
	if (!guided->munitionarch()->is_guided())
	{
		return -3;
	}

	if (guided->get_target() != target || guided->get_sub_target() != subObj)
	{
		bool own = client == -1 || client == static_cast<int>(Space_GetClientID());
		if (!SinglePlayer() || own)
		{
			guided->set_target(target);
			guided->set_sub_target(subObj);
		}
		if (own)
		{
			XSetTarget info;
			info.ship = get_id();
			info.slot = SUBOBJ_ID_NONE;
			info.target = target ? target->get_id() : 0;
			info.subObjID = subObj;
			g_pServer->SetTarget(clientID, info);
		}
	}
	return 0;
}
