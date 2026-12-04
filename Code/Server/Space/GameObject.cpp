#include <algorithm>

#include <Common/Archetype.h>
#include <Common/CEqObj.h>
#include <Common/Collision.h>
#include <Common/IBehaviorManager.h>
#include <Common/PhySys.h>

#include "ServerInternal.h"
#include "StarSystem.h"
#include "Space/GameObject.h"
#include "Space/SpaceDefs.h"

/*
 * GameObject.cpp
 *
 * The server's object of everything in space: connecting to a star system,
 * the damage of the hull, invulnerability, and the IObjAffect side that a
 * plain object does not support.
 */

namespace
{
	// What the IObjAffect functions answer for what an object cannot do.
	const int NOT_SUPPORTED = -3;
	const FORMATION_RTYPE NO_FORMATION = static_cast<FORMATION_RTYPE>(-8);
}

int ExplosionThirds(const Archetype::Explosion& explosion, const Vector& position, const Vector& center, float radius)
{
	const float rangeSq = explosion.radius * explosion.radius;
	float distanceSq = (position - center).magnitude_squared() - radius * radius;
	if (distanceSq < 0.0f)
	{
		distanceSq = 0.0f;
	}

	if (distanceSq < rangeSq * (1.0f / 9.0f))
	{
		return 3;
	}
	if (distanceSq < rangeSq * (4.0f / 9.0f))
	{
		return 2;
	}
	if (distanceSq < rangeSq)
	{
		return 1;
	}
	return 0;
}

bool IsDamagingExplosion(const Archetype::Explosion* explosion)
{
	return explosion != nullptr && explosion->radius > 0.0001 &&
		(explosion->impulse > 0.0001 || explosion->hullDamage > 0.0001 || explosion->energyDamage > 0.0001);
}

GameObject::GameObject() : lastDamageTime(0.0), starSystem(nullptr), invulnerable(false), playerProof(false),
	maxHitPtsLoss(1.0f), dead(false), damageCallback(false)
{
	pendingDamage.set_cause(DC_ADMIN);
}

GameObject::~GameObject()
{
	advise(false);
	cobj->Release();
}

bool GameObject::object_destroyed(DestroyType type, unsigned int)
{
	csimple()->set_hit_pts(0.0f);
	starSystem->object_destroyed(this, type);
	kill();
	return true;
}

void GameObject::kill()
{
	dead = true;

	// A single player's own objects are the client's: it connected them.
	if (!SinglePlayer() || csimple()->GetOwnerPlayer() == 0)
	{
		csimple()->disconnect(starSystem);
	}
}

bool GameObject::is_dead() const
{
	return dead;
}

void GameObject::connect(StarSystem* system, const PhySys::CreateParms* parms)
{
	starSystem = system;
	if (parms != nullptr)
	{
		cobj->remake_physical(*parms, 0.0f);
	}

	// A multiplayer client flies its own ship: the server follows what it
	// reports.
	if (!SinglePlayer() && csimple()->GetOwnerPlayer() != 0)
	{
		PhySys::RCBegin(csimple(), cobj->get_position(), cobj->get_velocity(), Quaternion(cobj->get_orientation()),
			cobj->get_angular_velocity());
	}

	if (!SinglePlayer() || csimple()->GetOwnerPlayer() == 0)
	{
		csimple()->connect(system);
	}
}

void GameObject::disconnect(PhySys::CreateParms* parms)
{
	CObject* object = cobj;
	starSystem->remove_object(CObjectCast<CSimple>(object)->get_id());

	if (!SinglePlayer() && csimple()->GetOwnerPlayer() != 0)
	{
		PhySys::RCEnd(csimple());
	}

	// The physics the object comes back with.
	if (parms != nullptr)
	{
		parms->mass = object->get_mass();
		parms->hasInertia = true;
		parms->momentOfInertia = object->get_moment_of_inertia();
		parms->collisionState = PhySys::GetCollisionState(object);
		PhySys::GetDamping(object, parms->linearDamping, parms->angularDamping);
		// (Cut to the buffer; the original copied without a limit.)
		CopyTruncated(parms->collisionGroup, sizeof(parms->collisionGroup), PhySys::GetCollisionGroup(object));
	}

	object->unmake_physical();

	if (!SinglePlayer() || csimple()->GetOwnerPlayer() == 0)
	{
		csimple()->disconnect(starSystem);
	}

	starSystem = nullptr;
}

void GameObject::notify_behavior(int id)
{
	CEqObj* eqobj = CObjectCast<CEqObj>(cobj);
	if (eqobj == nullptr)
	{
		return;
	}

	IBehaviorManager* behavior = eqobj->get_behavior_interface();
	if (behavior != nullptr)
	{
		struct
		{
			unsigned int unknown00;
			unsigned int unknown04;
			int id;
		} data = { 0, 0, id };

		IBehaviorManager::Message message;
		message.type = BEHAVIOR_MSG_OBJECT_GONE;
		message.data = &data;
		behavior->receive(message);
	}
}

bool GameObject::update(float)
{
	return !is_dead();
}

void GameObject::process_collision(const ObjCollision& collision)
{
	// A player's object reports its own collisions.
	if (collision.other->get_id() == 0 || collision.other->csimple()->GetOwnerPlayer() != 0)
	{
		return;
	}

	Vector velocity = get_velocity() - collision.other->get_velocity();
	const float damage = Collision::CalcCollisionDamage(velocity.magnitude(), collision.other->get_mass(), get_mass());

	SSPObjCollisionInfo info;
	info.unknown00 = get_id();
	info.unknown04 = collision.subObj;
	info.unknown08 = collision.other->get_id();
	info.unknown0C = collision.otherSubObj;
	info.unknown10 = damage;
	starSystem->object_collision(info, collision.other);
}

void GameObject::process_damage_hit(const DamageHit& hit, DamageList& damage)
{
	if (hit.subObj == SUBOBJ_ID_ROOT || hit.subObj == SUBOBJ_ID_NONE)
	{
		damage_hull(hit.damage, damage);
	}
}

void GameObject::process_munition_impact(const MunitionImpact& impact, DamageList& damage)
{
	if (impact.subObj == SUBOBJ_ID_ROOT || impact.subObj == SUBOBJ_ID_NONE)
	{
		damage_hull(impact.munition->hullDamage, damage);
	}
}

void GameObject::process_explosion_damage(const ExplosionDamageEvent& explosion, DamageList& damage)
{
	Vector center;
	const float radius = cobj->get_physical_radius_r(center);
	const int thirds = ExplosionThirds(*explosion.explosion, explosion.position, center, radius);
	if (thirds == 0)
	{
		return;
	}

	const float resistance = cobj->get_archetype()->explosionResistance;
	damage_hull(explosion.explosion->hullDamage * resistance * (thirds / 3.0f), damage);
}

bool GameObject::damage_hull(float damage, DamageList& damage_list)
{
	if (damage == 0.0f)
	{
		return false;
	}

	float hitPts = damage_list.get_hit_pts_left(SUBOBJ_ID_ROOT);
	if (hitPts < 0.0f)
	{
		hitPts = csimple()->get_hit_pts();
	}

	float newHitPts = hitPts;
	if (damage > 0.0f)
	{
		newHitPts = hitPts - damage > 0.0f ? hitPts - damage : 0.0f;
	}
	else if (damage < 0.0f)
	{
		newHitPts = 0.0f;
	}

	// An invulnerable object loses no more than it may.
	if (ignores_damage(damage_list))
	{
		const float maxHitPts = csimple()->get_max_hit_pts();
		const float minRelative = 1.0f - get_max_hit_pts_loss();
		const float scale = 1.0f / maxHitPts;
		if (hitPts * scale < minRelative)
		{
			newHitPts = hitPts;
		}
		else if (newHitPts * scale < minRelative)
		{
			newHitPts = minRelative * maxHitPts;
		}
	}

	if (newHitPts == hitPts)
	{
		return false;
	}

	damage_list.add_damage_entry(SUBOBJ_ID_ROOT, newHitPts, DamageEntry::SOF_ALIVE);
	if (newHitPts <= 0.0f)
	{
		damage_list.set_destroyed(true);
		return true;
	}
	return false;
}

void GameObject::limit_damage(DamageList& damage, float relative_health)
{
	CSimple* simple = csimple();
	if (simple != nullptr && simple->get_relative_health() < relative_health)
	{
		damage.add_damage_entry(SUBOBJ_ID_ROOT, simple->get_hit_pts(), DamageEntry::SOF_ALIVE);
	}
}

void GameObject::apply_damage_list(DamageList& damage)
{
	if (in_damage_callback())
	{
		SERVER_ERROR("ID(0x%X) Arch(%s): Tried to apply damage of type %s within another damage callback.", get_id(),
			cobj->get_archetype()->archID.get_string(), DamageList::DmgCauseToString(damage.get_cause()));
	}

	set_damage_callback(true);

	if (!damage.damageEntries.empty())
	{
		for (const DamageEntry& entry : damage.damageEntries)
		{
			if (entry.subObj == SUBOBJ_ID_ROOT)
			{
				apply_damage_entry(entry);
			}
		}
		starSystem->damage_applied(this, damage);
	}

	if (damage.is_destroyed() && !is_dead() && !ignores_damage(damage))
	{
		object_destroyed(FUSE, damage.get_inflictor_id());
	}

	set_damage_callback(false);
}

void GameObject::apply_damage_entry(const DamageEntry& entry)
{
	csimple()->set_hit_pts(entry.health);
}

void GameObject::set_damage_callback(bool on)
{
	damageCallback = on;
	if (!on && !pendingDamage.damageEntries.empty())
	{
		DamageList damage = pendingDamage;
		pendingDamage.damageEntries.clear();
		apply_damage_list(damage);
	}
}

bool GameObject::ignores_damage(const DamageList& damage)
{
	if (damage.get_cause() >= DC_NON_COMBAT)
	{
		return false;
	}
	return damage.is_inflictor_a_player() ? is_player_proof() : is_invulnerable();
}

void GameObject::set_invulnerability(const Invulnerability& invulnerability)
{
	invulnerable = invulnerability.invulnerable;
	playerProof = invulnerability.playerProof;
	maxHitPtsLoss = invulnerability.maxHitPtsLoss;

	// The entry of the same id is replaced; the others add to the result.
	bool add = true;
	for (Invulnerability& entry : invulnerabilities)
	{
		if (entry.id == invulnerability.id)
		{
			entry = invulnerability;
			add = false;
		}
		else
		{
			invulnerable = invulnerable || entry.invulnerable;
			playerProof = playerProof || entry.playerProof;
			maxHitPtsLoss = (std::min)(maxHitPtsLoss, entry.maxHitPtsLoss);
		}
	}

	if (add)
	{
		invulnerabilities.push_back(invulnerability);
	}
}

unsigned int GameObject::get_object_type() const
{
	return csimple()->get_type();
}

void GameObject::set_relative_health(float health)
{
	pendingDamage.add_damage_entry(SUBOBJ_ID_ROOT, csimple()->get_max_hit_pts() * health, DamageEntry::SOF_ALIVE);
	if (health <= 0.0f)
	{
		pendingDamage.set_destroyed(true);
	}

	if (!in_damage_callback())
	{
		DamageList damage = pendingDamage;
		pendingDamage.damageEntries.clear();
		apply_damage_list(damage);
	}
}

void GameObject::set_flag(unsigned int client, int on)
{
	auto it = std::find(flaggedFor.begin(), flaggedFor.end(), client);
	if (on == 1)
	{
		if (it == flaggedFor.end())
		{
			flaggedFor.push_back(client);
		}
	}
	else if (on == 0 && it != flaggedFor.end())
	{
		flaggedFor.erase(it);
	}
}

bool GameObject::has_flag(unsigned int client)
{
	return std::find(flaggedFor.begin(), flaggedFor.end(), client) != flaggedFor.end();
}

//-----------------------------------------------------------------------------
// IObjAffect
//-----------------------------------------------------------------------------

int GameObject::set_throttle(float)
{
	return NOT_SUPPORTED;
}

int GameObject::set_axis_throttle(const Vector&)
{
	return NOT_SUPPORTED;
}

int GameObject::set_nudge_vec(const Vector&)
{
	return NOT_SUPPORTED;
}

int GameObject::set_strafe_dir(StrafeDir)
{
	return NOT_SUPPORTED;
}

FORMATION_RTYPE GameObject::set_formation_leader(IObjRW*)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::set_formation_offset(const Vector&)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::add_formation_follower(IObjRW*)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::remove_formation_follower(IObjRW*)
{
	return NO_FORMATION;
}

int GameObject::get_formation_follower_count()
{
	return 0;
}

FORMATION_RTYPE GameObject::set_follow_leader(IObjRW*)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::set_follow_offset(const Vector&)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::add_follow_follower(IObjRW*)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::remove_follow_follower(IObjRW*)
{
	return NO_FORMATION;
}

int GameObject::fire_weapons(const unsigned short*, unsigned int, const Vector*, int)
{
	return NOT_SUPPORTED;
}

int GameObject::jettison_cargo(unsigned short, unsigned int, unsigned int)
{
	return NOT_SUPPORTED;
}

int GameObject::tractor_objects(const unsigned short&, const std::vector<IObjRW*>&, int)
{
	return NOT_SUPPORTED;
}

int GameObject::tractor_single(const unsigned short&, IObjRW*, int)
{
	return NOT_SUPPORTED;
}

int GameObject::set_gun_target(const unsigned short&, IObjRW*, unsigned short, int)
{
	return NOT_SUPPORTED;
}

int GameObject::set_target(IObjRW*, unsigned short, int)
{
	return NOT_SUPPORTED;
}

int GameObject::toggle_item(const unsigned short&, bool, int)
{
	return NOT_SUPPORTED;
}

int GameObject::toggle_cruise(bool, bool, int)
{
	return NOT_SUPPORTED;
}

int GameObject::toggle_thrusters(bool, int)
{
	return NOT_SUPPORTED;
}

int GameObject::use_item(unsigned short, unsigned int, int)
{
	return NOT_SUPPORTED;
}

int GameObject::request_event(unsigned int, const unsigned int&, const unsigned int&, unsigned int, RequestCB*)
{
	return NOT_SUPPORTED;
}

int GameObject::request_cancel(unsigned int, const unsigned int&, unsigned int)
{
	return NOT_SUPPORTED;
}

int GameObject::go_tradelane(const IObjInspect*, const IObjInspect*, bool, float)
{
	return NOT_SUPPORTED;
}

int GameObject::stop_tradelane()
{
	return NOT_SUPPORTED;
}

int GameObject::request_dock_cancel(unsigned int, unsigned int)
{
	return NOT_SUPPORTED;
}

int GameObject::instant_dock(unsigned int)
{
	return NOT_SUPPORTED;
}

int GameObject::send_message(unsigned int)
{
	return NOT_SUPPORTED;
}
