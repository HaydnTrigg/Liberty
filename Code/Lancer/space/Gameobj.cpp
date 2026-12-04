#include <cstdint>

#include <Common/Archetype.h>
#include <Common/CMunition.h>
#include <Common/CObject.h>
#include <Common/CProjectile.h>
#include <Common/CSimple.h>
#include <Common/Collision.h>
#include <Common/Common.h>
#include <Common/ObjectType.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RendComp/ICamera.h>
#include <RendComp/IRenderer.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>
#include <Shading/IMaterialBatcher.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/ArchLod.h"
#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/RenderMgr.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "network/ServerConnect.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/CreateEffect.h"
#include "space/Effect.h"
#include "space/EffectTypes.h"
#include "space/Explosion.h"
#include "space/FLAppearance.h"
#include "space/GameObject.h"
#include "space/Space.h"
#include "space/StarSys.h"

/*
 * space/Gameobj.cpp
 *
 * The client's objects of space: GameObject, the client side of a Common.dll
 * object. It keeps the object's actions, effects, hit effects and hit
 * sounds, draws the object for a camera at the detail level its distance
 * asks for, hands collisions to both sides (the damage to the server where
 * the client is the authority) and makes the object go - it vanishes, or
 * its explosion goes off.
 */

namespace
{
	// The slots of the hit effects (GameObject::hitEffects): a new one
	// replaces an empty or finished one, else the one with the least run time.
	const int HIT_EFFECT_SLOTS = 3;

	// The object types whose objects the neural net may list (on_created).
	const unsigned int LISTED_TYPES = OBJ_LOOT | OBJ_SHIPS | OBJ_SOLARS;

	// The object types lit by the system's lights alone (set_lights).
	const unsigned int SELF_LIT_TYPES = OBJ_MOON | OBJ_PLANET | OBJ_SUN | OBJ_JUMP_HOLE;

	// The renderer's result from which the material batcher is flushed.
	const int FLUSH_VISIBILITY = 3;

	// IObjAffect's results.
	const int NOT_SUPPORTED = -3;
	const FORMATION_RTYPE NO_FORMATION = static_cast<FORMATION_RTYPE>(-8);

	// The effect's orientation turned so that its y axis is the direction
	// (GetDirectionMatrix gives it as the z axis), at the position in the
	// object's frame.
	Transform DirectionTransform(const Transform& object, const Vector& direction, const Vector& position)
	{
		Transform transform(object.get_orientation());
		Matrix orientation = GetDirectionMatrix(transform, direction);
		Vector k = orientation.get_k();
		orientation.set_k(orientation.get_j());
		orientation.set_j(-k);
		transform.set_orientation(orientation);
		transform.set_position(position);
		return transform;
	}
}

GameObject::GameObject(unsigned int kind) : next(nullptr), prev(nullptr), kind(kind), zoneTimer(0.0f), zone(nullptr),
	zoneImmersion(0.0f), explosion(nullptr), vanished(false), unknown44_1(false), fused(false), textLaidOut(false),
	textScreenWidth(0), hitEffects{}, attitude(0), attitudeCalls(-1), scanned(false)
{
}

GameObject::~GameObject()
{
	text.clear();

	for (ObjectSound& sound : sounds)
	{
		if (sound.source != nullptr)
		{
			sound.source->stop();
			sound.source->Release();
		}
	}

	for (Effect*& effect : hitEffects)
	{
		if (effect != nullptr)
		{
			effect->stop();
			effect->release();
			effect = nullptr;
		}
	}

	effects.clear(0);
	actions.free();
	if (explosion != nullptr)
	{
		Explosion_Release(explosion);
	}
	CBase::advise(false);
	if (cobj != nullptr)
	{
		cobj->Release();
	}
}

void GameObject::make_cobject(Archetype::Root* arch)
{
	create_cobject(CObject::COBJECT_MASK, arch);
}

void GameObject::create_cobject(CObject::Class cls, Archetype::Root* arch)
{
	CBase::cobject(CObject::Alloc(cls));
	arch->create_instance(CBase::cobject());
	DALib::Engine->update_instance(CBase::cobject()->index, 0, 0.0f);
	CBase::advise(true);
}

void GameObject::on_created()
{
	const ID_String& explosionArch = CBase::cobject()->get_archetype()->explosionArch;
	if (!explosionArch.IsEmpty())
	{
		explosion = Archetype::GetExplosion(explosionArch);
		if (explosion != nullptr)
		{
			Explosion_AddRef(explosion);
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Archtype(%s) explosion_arch(%s) not found.",
				__FILE__, __LINE__, cobj->get_archetype()->archID.get_string(), explosionArch.get_string());
		}
	}

	// Only Simples have objects of these types (any other object's type is 0).
	unsigned int type;
	get_type(type);
	if ((type & LISTED_TYPES) != 0 && static_cast<Simple*>(this)->listed)
	{
		NeuroNet_Watch(static_cast<Simple*>(this));
	}
}

void GameObject::set_owner_player(unsigned int client)
{
	CSimple::cast(cobj)->SetOwnerPlayer(client);
}

float GameObject::get_radius(Vector& center)
{
	return cobj->hierarchy_radius(center);
}

ObjectLod GameObject::get_lod(ICamera* camera, const ObjectLod* forced)
{
	if (forced != nullptr && forced->visibility != 0)
	{
		return *forced;
	}

	Vector center;
	float radius = get_radius(center);
	Vector view = camera->get_inverse_transform().rotate_translate(center);

	ObjectLod lod(camera->object_visibility(view, radius), -1);
	if (lod.visibility < VS_PARTIALLY_VISIBLE)
	{
		return lod;
	}

	// Near: level 0; beyond distance_render level 1, beyond the LOD range
	// level 2.
	float distance = view.magnitude_squared();
	lod.level = 0;
	Archetype::CliRoot* cli = cliarch();
	if (cli->distanceRender > 0.0f)
	{
		if (distance < cli->distanceRender * cli->distanceRender)
		{
			return lod;
		}
		lod.level = 1;
	}
	if (cli->lodRange > 0.0f && distance > cli->lodRange * cli->lodRange)
	{
		lod.level = 2;
	}
	return lod;
}

void GameObject::pre_draw()
{
}

ObjectLod GameObject::draw(ICamera* camera, ObjectLod lod, const Transform* modifier, IMaterial* appearance)
{
	pre_draw();
	lod = get_lod(camera, &lod);
	if (lod.visibility < VS_PARTIALLY_VISIBLE || lod.level >= 2)
	{
		return lod;
	}

	if (lod.level < 1)
	{
		effects.purge();
	}
	set_lights(camera);

	// The player's own ship at the lowest level of detail when the
	// archetypes' scale is low.
	RenderFlags flags;
	if (this != Space_GetPlayer())
	{
		flags = RF_RELATIVE_LOD;
	}
	else
	{
		float scale;
		ArchLod_GetOptions(&scale);
		if (scale <= 0.75f)
		{
			ArchLod_SetInstanceLod(get_index(), 1, nullptr);
			flags = RF_SAME_LOD;
		}
		else
		{
			flags = 0;
		}
	}
	if (lod.visibility == VS_FULLY_VISIBLE && lod.level <= 0)
	{
		flags |= RF_DONT_CULL_FRUSTUM;
	}

	const Transform* transform = nullptr;
	if (modifier != nullptr)
	{
		transform = modifier;
		flags |= RF_DONT_CULL_FRUSTUM | RF_TRANSFORM_LOCAL;
	}

	INSTANCE_INDEX index = get_index();
	const char* envmap = cliarch()->envmapMaterial.value;
	if (PerfOptions::GetEnumOption(PerfOptions::USE_ENVIRONMENT_MAPS) > 0.0f && lod.level < 1 && appearance == nullptr &&
		*envmap != '\0')
	{
		// The appearance takes the material's name.
		if (Appearance_GetMaterial(APPEARANCE_ENVMAP, &appearance))
		{
			Appearance_SetValue(index, reinterpret_cast<uintptr_t>(envmap));
		}
	}

	int drawn = DALib::Renderer->render_instance(camera, index, 1.0f, flags, transform, appearance);
	if (drawn >= FLUSH_VISIBILITY)
	{
		DALib::MaterialBatcher->flush(TRUE);
	}

	return ObjectLod(static_cast<unsigned short>(drawn), -1);
}

void GameObject::set_lights(ICamera* camera)
{
	Vector center;
	float radius = get_radius(center);
	unsigned int type;
	get_type(type);
	bool all = (type & SELF_LIT_TYPES) == 0;
	if (Effect_GetPerfOption() < 0.999f)
	{
		all = false;
	}
	StarSys_LightObject(get_position(), radius, camera, zone, zoneImmersion, all);
}

void GameObject::set_vanished(bool vanish)
{
	vanished = vanish;
	if (CBase::cobject() != nullptr)
	{
		CBase::cobject()->enable_collisions_r(false);
	}
}

void GameObject::unknown164(bool value)
{
	unknown44_1 = value;
}

void GameObject::update(float dt)
{
	actions.update(dt);
	update_zone(dt);
}

void GameObject::collide(const CollisionInfo& info, unsigned short sub_obj, GameObject* other, unsigned short other_sub_obj)
{
	other->hit_by_object(info, other_sub_obj, this, sub_obj);
	hit_object(info, sub_obj, other, other_sub_obj);
}

void GameObject::hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
	unsigned short other_sub_obj)
{
	float damage = Collision::CalcCollisionDamage(info.impulse.magnitude(), get_mass(), other->get_mass());
	EffectArch* effect = cliarch()->GetHitEffect(damage);
	add_hit_effect(other->get_id(), effect, info.position, info.normal, nullptr);
}

void GameObject::hit_by_munition(const CollisionInfo& info, unsigned short sub_obj, GameObject* munition)
{
	const Archetype::Munition* arch = static_cast<const Archetype::Munition*>(CProjectile::cast(munition->cobj)->projarch());
	EffectArch* effect = cliarch()->GetHitEffect(arch->hullDamage);
	add_hit_effect(CMunition::cast(munition->cobj)->get_owner(), effect, info.position, info.normal, nullptr);

	const Archetype::CliMunition* cli = static_cast<const Archetype::CliMunition*>(arch->cliObj);
	add_impact_effect(cli->GetHitEffect(), info.position, info.normal, munition->cobj->get_velocity(), nullptr);
}

void GameObject::set_remote_gun_target(unsigned short gun, unsigned int target, unsigned short sub_target)
{
}

void GameObject::hit_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other, unsigned short other_sub_obj)
{
	// The client tells the server of the damage it is the authority for: in
	// single player, or to an object of its own player.
	if (other->get_id() == 0 || (!SinglePlayer() && other->owner_player() != clientID))
	{
		return;
	}

	Vector velocity = get_velocity() - other->get_velocity();
	float damage = Collision::CalcCollisionDamage(velocity.magnitude(), other->get_mass(), get_mass());

	SSPObjCollisionInfo hit;
	hit.unknown00 = get_id();
	hit.unknown04 = sub_obj;
	hit.unknown08 = other->get_id();
	hit.unknown0C = other_sub_obj;
	hit.unknown10 = damage;
	g_pServer->SPObjCollision(hit, clientID);
}

void GameObject::add_hit_effect(unsigned int attacker, EffectArch* arch, const Vector& position, const Vector& normal,
	EffectInstance* unused)
{
	if (this == Space_GetPlayer() && !GetConfigOption(CONFIG_SURFACE_HIT_EFFECTS))
	{
		return;
	}
	if (arch == nullptr)
	{
		return;
	}

	if (arch->vis_effect != nullptr)
	{
		ParticleEffect* effect = new ParticleEffect(0);
		if (!effect->start_effect(arch))
		{
			effect->release();
		}
		else
		{
			int slot = 0;
			float least = 100.0f;
			for (int i = 0; i < HIT_EFFECT_SLOTS; i++)
			{
				ParticleEffect* hit = static_cast<ParticleEffect*>(hitEffects[i]);
				if (hit == nullptr || hit->stopped)
				{
					slot = i;
					break;
				}
				if (hit->runTime < least)
				{
					least = hit->runTime;
					slot = i;
				}
			}
			if (hitEffects[slot] != nullptr)
			{
				static_cast<ParticleEffect*>(hitEffects[slot])->release_alchemy();
				hitEffects[slot]->stop();
				hitEffects[slot]->release();
			}
			hitEffects[slot] = effect;

			// Attached at the point in the object's frame, its y axis the
			// normal.
			const Transform& world = cobj->get_transform();
			Vector localPosition = world.inverse_rotate_translate(position);
			Vector localNormal = world.inverse_rotate(normal);
			effect->attach(this, get_index(), DirectionTransform(cobj->get_transform(), localNormal, localPosition));
		}
	}
	if (arch->snd_effect != nullptr)
	{
		play_hit_sound(attacker, arch->snd_effect, position);
	}
}

void GameObject::add_impact_effect(EffectArch* arch, const Vector& position, const Vector& normal, const Vector& velocity,
	EffectInstance* instance)
{
	if (this == Space_GetPlayer() && !GetConfigOption(CONFIG_SPLASH_HIT_EFFECTS))
	{
		return;
	}
	if (arch == nullptr || !EffectType_IsEnabled(arch->effect_type))
	{
		return;
	}

	// Attached at the point in the object's frame, its y axis the incoming
	// direction reflected about the normal.
	const Transform& world = cobj->get_transform();
	Vector localPosition = world.inverse_rotate_translate(position);
	Vector localNormal = world.inverse_rotate(normal);
	Vector localVelocity = world.inverse_rotate(velocity);
	Vector direction = reflection(localNormal, -localVelocity);
	Transform transform = DirectionTransform(cobj->get_transform(), direction, localPosition);
	basicEffectFactory.create(arch, this, get_index(), &transform, instance);
}

void GameObject::play_hit_sound(unsigned int attacker, Archetype::ISound* sound, const Vector& position)
{
	if (sound == nullptr || sound->get_lod_sound() == nullptr)
	{
		return;
	}

	// The attacker's source that plays the same sound, else one that has
	// finished (now the attacker's), else a new one attached to the object.
	Sound::Source* source = nullptr;
	for (ObjectSound& entry : sounds)
	{
		if (entry.attacker == attacker && entry.source->arch->nickname.id == sound->get_lod_sound()->nickname.id)
		{
			source = entry.source;
			break;
		}
	}
	if (source == nullptr)
	{
		for (ObjectSound& entry : sounds)
		{
			if (!entry.source->is_on())
			{
				source = entry.source;
				entry.attacker = attacker;
				break;
			}
		}
	}
	if (source == nullptr)
	{
		source = new Sound::Source3D;
		source->attach(get_index(), Transform());
		sounds.push_back({attacker, source});
	}

	source->set_position(position);
	source->set_pitch(sound->get_pitch());
	if (source->is_on())
	{
		source->set_offset(0);
	}
	else
	{
		source->play(sound, 0);
	}
}

void GameObject::apply_damage(const DamageList* damage)
{
}

void GameObject::destroy(DestroyType type)
{
	switch (type)
	{
	case FUSE:
		fused = true;
		explode(nullptr);
		break;

	case VANISH:
		set_vanished(true);
		break;

	default:
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "Invalid DestroyType!");
		break;
	}
}

void GameObject::explode(const Vector* position)
{
	if (explosion == nullptr)
	{
		set_vanished(true);
		return;
	}

	effects.clear(0);
	actions.add(Explosion_CreateAction(explosion, this, position != nullptr ? *position : get_position()));
}

void GameObject::update_zone(float dt)
{
}

// ---- IObjAffect: nothing of it works on a client object ----------------------

int GameObject::set_throttle(float throttle)
{
	return NOT_SUPPORTED;
}

int GameObject::set_axis_throttle(const Vector& throttle)
{
	return NOT_SUPPORTED;
}

int GameObject::set_nudge_vec(const Vector& nudge)
{
	return NOT_SUPPORTED;
}

int GameObject::set_strafe_dir(StrafeDir direction)
{
	return NOT_SUPPORTED;
}

FORMATION_RTYPE GameObject::set_formation_leader(IObjRW* leader)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::set_formation_offset(const Vector& offset)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::add_formation_follower(IObjRW* follower)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::remove_formation_follower(IObjRW* follower)
{
	return NO_FORMATION;
}

int GameObject::get_formation_follower_count()
{
	return 0;
}

FORMATION_RTYPE GameObject::set_follow_leader(IObjRW* leader)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::set_follow_offset(const Vector& offset)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::add_follow_follower(IObjRW* follower)
{
	return NO_FORMATION;
}

FORMATION_RTYPE GameObject::remove_follow_follower(IObjRW* follower)
{
	return NO_FORMATION;
}

int GameObject::fire_weapons(const unsigned short* guns, unsigned int count, const Vector* target, int client)
{
	return NOT_SUPPORTED;
}

int GameObject::jettison_cargo(unsigned short id, unsigned int count, unsigned int client)
{
	return NOT_SUPPORTED;
}

int GameObject::tractor_objects(const unsigned short& tractor, const std::vector<IObjRW*>& objects, int client)
{
	return NOT_SUPPORTED;
}

int GameObject::tractor_single(const unsigned short& tractor, IObjRW* object, int client)
{
	return NOT_SUPPORTED;
}

int GameObject::set_gun_target(const unsigned short& gun, IObjRW* target, unsigned short sub_obj, int client)
{
	return NOT_SUPPORTED;
}

int GameObject::set_target(IObjRW* target, unsigned short sub_obj, int client)
{
	return NOT_SUPPORTED;
}

int GameObject::toggle_item(const unsigned short& id, bool on, int client)
{
	return NOT_SUPPORTED;
}

int GameObject::toggle_cruise(bool on, bool disrupted, int client)
{
	return NOT_SUPPORTED;
}

int GameObject::toggle_thrusters(bool on, int client)
{
	return NOT_SUPPORTED;
}

int GameObject::use_item(unsigned short id, unsigned int count, int client)
{
	return NOT_SUPPORTED;
}

int GameObject::request_event(unsigned int type, const unsigned int& target, const unsigned int& param, unsigned int unknown,
	RequestCB* callback)
{
	return NOT_SUPPORTED;
}

int GameObject::request_cancel(unsigned int type, const unsigned int& target, unsigned int unknown)
{
	return NOT_SUPPORTED;
}

int GameObject::go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, bool instant, float position)
{
	return NOT_SUPPORTED;
}

int GameObject::stop_tradelane()
{
	return NOT_SUPPORTED;
}

int GameObject::request_dock_cancel(unsigned int target, unsigned int unknown)
{
	return NOT_SUPPORTED;
}

int GameObject::instant_dock(unsigned int target)
{
	return NOT_SUPPORTED;
}

int GameObject::send_message(unsigned int message)
{
	return NOT_SUPPORTED;
}

// ---- The HUD's -----------------------------------------------------------------

unsigned int GameObject::get_attitude()
{
	// Looked up on the second call, then on every eighth.
	if (attitudeCalls <= 0)
	{
		attitudeCalls = attitudeCalls < 0 ? 1 : 8;
		GameObject* player = Space_GetPlayer();
		attitude = player != nullptr ? NeuroNet_GetAttitude(player, this) : 0;
	}
	else
	{
		attitudeCalls--;
	}
	return attitude;
}

bool GameObject::get_scanned()
{
	return scanned;
}

void GameObject::set_scanned(bool value)
{
	scanned = value;
}

TextBlock* GameObject::get_text()
{
	return &text;
}

bool GameObject::text_valid()
{
	return textScreenWidth == screenWidth && textLaidOut;
}

void GameObject::set_text_valid(bool valid)
{
	textLaidOut = valid;
	if (textLaidOut)
	{
		textScreenWidth = screenWidth;
	}
}
