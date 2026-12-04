#pragma once

#ifndef LANCER_SPACE_EFFECT_H
#define LANCER_SPACE_EFFECT_H

#include <list>

#include <DACOM/DACOM.h>
#include <Common/BaseWatcher.h>
#include <Common/IObjRW.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "cmn/PrimitiveBuilder.h"
#include "cmn/Sound.h"
#include "space/GameLit.h"

/*
 * space/Effect.h
 *
 * The effects of space: an Effect is the visual part of an effect (an
 * alchemy particle effect, a beam, the camera's flash, a light's flare, a
 * tractor beam ...), reference counted, attached to an object's engine
 * instance or free and moving with a velocity. Each frame the effects that
 * are shown are put into the list of their kind (their effect type) and
 * updated and drawn from there (Effect_DrawList); a stopped effect is never
 * listed again and goes with its last reference.
 *
 * An EffectInstance holds the three parts made for an effect archetype - the
 * effect, its sound and its light - with a reference to each; an object keeps
 * those of its effects in its EffectList. The makers of the parts are the
 * effect factories (space/CreateEffect.h).
 */

class INI_Reader;
struct EffectArch;
struct GameObject;
struct ICamera;
struct IFxEffect;
struct IFxNode;
struct VisBeamArch;
struct VisEffectArch;
struct Effect;

// An effect's place in the list of its kind.
struct EffectLink
{
	EffectLink()
	{
		effect = nullptr;
		prev = nullptr;
		next = nullptr;
	}

	EffectLink* next;
	EffectLink* prev;
	Effect* effect;					// its effect while it is listed
};

struct Effect
{
	// ParticleEffect-sized blocks come from a heap of their own, the others
	// from malloc.
	static void* operator new(size_t size);
	static void operator delete(void* p, size_t size);

	// Identity transform, no instance, one reference.
	Effect(int kind);

	// Its archetype: its kind (unless it has one) and its type's priority.
	virtual bool start_effect(EffectArch* arch);

	// Stopped: listed for the frame, detached at its world position, never
	// listed again.
	virtual void stop();

	// Its bounding sphere: the centre; the radius returned.
	virtual float get_sphere(Vector& center) = 0;

	// Its strength (0 - 1).
	virtual void set_strength(float strength);

	// Active this frame (false: it leaves its list).
	virtual bool is_active() = 0;

	// Seen by the camera this frame.
	virtual bool update_visibility(float seconds, ICamera* camera) = 0;

	// Its frame; true: draw it.
	virtual bool update(float seconds, ICamera* camera) = 0;

	virtual bool draw(ICamera* camera) = 0;

	virtual ~Effect();

	// One more reference; the references.
	int addref();

	// One reference less (the last deletes it); the references left.
	int release();

	// The object it belongs to (null: none).
	void set_owner(GameObject* object);

	// Into its kind's list for this frame, holding a reference (once; never a
	// stopped one).
	void add();

	// Its bounding sphere at least partly seen by the camera.
	bool visible(ICamera* camera);

	// Its transform in the world - through its owner's instance when attached.
	void get_world_transform(Transform& world) const;
	Transform get_world_transform() const;

	// Its owner let go: kept where the owner's instance put it, moving at the
	// object's velocity. Without an owner it stops.
	void detach();

	// Attached to an object's instance at a transform in its frame (null,
	// -1: left where it is); no velocity of its own.
	void attach(IObjRW* object, INSTANCE_INDEX instance, const Transform& transform);

	// Shown this frame: the flag set, into its kind's list.
	void show()
	{
		thisFrame = true;
		add();
	}

	void set_transform(const Transform& t)
	{
		transform = t;
	}

	void set_velocity(const Vector& v)
	{
		velocity = v;
	}

	VisEffectArch* arch;			// its look (ParticleEffect's destructor releases it when it holds a reference)
	bool thisFrame;					// set by the users each frame
	bool stopped;					// never listed again
	float priority;					// its type's priority (1 at construction)
	Transform transform;
	INSTANCE_INDEX instance;		// the engine instance it is attached to (-1: none)
	Watcher<IObjRW> owner;			// the object it belongs to
	Vector velocity;				// (free effects) the velocity it moves with
	int refs;
	int kind;						// its effect type: the list it goes into
	EffectLink link;				// its place in its kind's list
};

// An alchemy particle effect.
struct ParticleEffect : public Effect
{
	ParticleEffect(int kind);

	// The alchemy objects let go and the look released, each when it holds them.
	virtual ~ParticleEffect();

	// Its type's look (vis_effect, or vis_generic below the detail setting).
	bool start_effect(EffectArch* arch) override;

	// Stopped; with an alchemy effect only listed and detached: the effect
	// plays on and is told to finish.
	void stop() override;

	// Where it is, its radius.
	float get_sphere(Vector& center) override;

	void set_strength(float strength) override;

	bool is_active() override
	{
		return true;
	}

	bool update_visibility(float seconds, ICamera* camera) override;
	bool update(float seconds, ICamera* camera) override;
	bool draw(ICamera* camera) override;

	// Its node and alchemy effect made once (false: not started).
	bool create_alchemy();

	// Its alchemy effect's level of detail, 0 - 1.
	virtual void set_lod(float lod);

	// Its alchemy effect and node let go.
	void release_alchemy();

	IFxEffect* effect;				// its alchemy effect
	IFxNode* node;					// its FxNode (handed back to alchemy, then released)
	float radius;
	float runTime;					// its type's run_time (-1 at construction)
	bool shown;						// update_visibility's result
	bool ownsAlchemy;				// the destructor lets the alchemy objects go
	bool ownsArch;					// the destructor releases the look
	bool started;					// start_effect succeeded
	float lod;						// the level of detail update hands set_lod (1 at construction)
};

// The beam of a gun's bullet (space/Munition.h's Beam).
struct BeamEffect : public Effect
{
	// One beam effect more.
	BeamEffect(int kind);

	// One beam effect fewer.
	virtual ~BeamEffect();

	// Its archetype's beam look.
	bool start_effect(EffectArch* arch) override;

	// Stopped, its fade kept within range.
	void stop() override;

	float get_sphere(Vector& center) override
	{
		Transform world = get_world_transform();
		center = world.get_position();
		return radius;
	}

	bool is_active() override
	{
		return true;
	}

	bool update_visibility(float seconds, ICamera* camera) override;

	// Its time, its fade.
	bool update(float seconds, ICamera* camera) override;

	// Drawn by its look's type.
	bool draw(ICamera* camera) override;

	// The beams' vertices drawn, additive, with the shape code_beam.
	static void draw_batch(ICamera* camera);

	bool draw_spear(const Transform& world, float travelled, float fade);
	bool draw_bolt(const Transform& world, float travelled, float fade);

	// The beam's speed: the time it takes to pass.
	void set_speed(float speed);

	void set_hit(bool hit, bool player);

	// The beams' vertices (Effect_DrawList resets it before the beams are drawn).
	static PrimitiveBuilder builder;

	VisBeamArch* beamArch;			// its look (set_speed reads its lengths)
	bool shown;						// update_visibility's result; draw clears it
	bool hit;						// set_hit
	bool player;					// set_hit
	bool playerShot;				// the player's own shot (Beam::start)
	float radius;					// its bounding sphere's radius (50 at construction)
	float elapsed;					// since it started (-1 at construction)
	float fading;					// the time left to fade (-1 at construction)
	float passTime;					// the time the beam takes to pass (0.1 at construction)
};

// The camera's flash to white.
struct CameraParticles : public Effect
{
	CameraParticles();

	// The flash started - unless the camera is too far.
	bool start_effect(EffectArch* arch) override;

	// The origin, radius 100.
	float get_sphere(Vector& center) override;

	bool is_active() override
	{
		return true;
	}

	// Always seen.
	bool update_visibility(float seconds, ICamera* camera) override;

	// The flash's time - then faded back in, stopped.
	bool update(float seconds, ICamera* camera) override;

	// Nothing to draw.
	bool draw(ICamera* camera) override;

	float timeLeft;					// the flash's time left: twice the fade's time, shorter with the camera's distance
	bool closeBy;					// the camera within the near distance (true at construction)
	ICamera* camera;				// the camera it was started for
};

// The three parts made for an effect archetype, a reference held to each.
struct EffectInstance
{
	EffectInstance() : arch(nullptr), sound(nullptr), effect(nullptr), light(nullptr)
	{
	}

	// An effect of its own, one more reference.
	EffectInstance(Effect* e) : arch(nullptr), sound(nullptr), effect(e), light(nullptr)
	{
		addref();
	}

	// Its parts given, one more reference to each.
	EffectInstance(EffectArch* a, Effect* e, Sound::Source* s, GameLight* l) : arch(a), sound(s), effect(e), light(l)
	{
		addref();
	}

	EffectInstance(const EffectInstance& other) : arch(other.arch), sound(other.sound), effect(other.effect), light(other.light)
	{
		addref();
	}

	~EffectInstance()
	{
		release();
	}

	// Its parts let go, the other's taken.
	EffectInstance& operator=(const EffectInstance& other)
	{
		release();
		arch = other.arch;
		effect = other.effect;
		if (effect)
		{
			effect->addref();
		}
		sound = other.sound;
		if (sound)
		{
			sound->AddRef();
		}
		light = other.light;
		if (light)
		{
			light->addref();
		}
		return *this;
	}

	void addref()
	{
		if (effect)
		{
			effect->addref();
		}
		if (sound)
		{
			sound->AddRef();
		}
		if (light)
		{
			light->addref();
		}
	}

	void release()
	{
		if (effect)
		{
			effect->release();
			effect = nullptr;
		}
		if (sound)
		{
			sound->Release();
			sound = nullptr;
		}
		if (light)
		{
			light->release();
			light = nullptr;
		}
		arch = nullptr;
	}

	// Its parts stopped at once - the effect, the sound (detached first), the
	// light (off) - and let go.
	void stop()
	{
		if (effect)
		{
			effect->stop();
		}
		if (sound)
		{
			sound->attach(-1, Transform());
			sound->stop();
		}
		if (light)
		{
			light->stop_animation();
			light->disable();
		}
		release();
	}

	// Its parts placed at the transform.
	void set_transform(const Transform& transform)
	{
		if (effect)
		{
			effect->set_transform(transform);
		}
		if (sound)
		{
			sound->set_position(transform.translation);
		}
		if (light)
		{
			light->place(transform);
		}
	}

	// Its parts moving with the velocity.
	void set_velocity(const Vector& velocity)
	{
		if (effect)
		{
			effect->set_velocity(velocity);
		}
		if (sound)
		{
			sound->set_velocity(velocity);
		}
		if (light)
		{
			light->set_velocity(velocity);
		}
	}

	// Its parts attached to the object's instance at the transform.
	void attach(IObjRW* object, INSTANCE_INDEX instance, const Transform& transform)
	{
		if (effect)
		{
			effect->attach(object, instance, transform);
		}
		if (sound)
		{
			sound->attach(instance, transform);
		}
		if (light)
		{
			light->attach(instance, transform);
		}
	}

	// The effect's strength.
	void set_strength(float strength)
	{
		if (effect)
		{
			effect->set_strength(strength);
		}
	}

	// A part still plays: the effect is not stopped, the sound plays or the
	// light has no animation.
	bool alive() const
	{
		if (effect && !effect->stopped)
		{
			return true;
		}
		if (sound && sound->is_on())
		{
			return true;
		}
		if (light && !light->anim.frames)
		{
			return true;
		}
		return false;
	}

	EffectArch* arch;
	Sound::Source* sound;
	Effect* effect;
	GameLight* light;
};

// The effects of an object (GameObject::effects).
struct EffectList
{
	~EffectList()
	{
		clear(0);
	}

	// A copy (references to its parts) at the end.
	void add(const EffectInstance& instance);

	// False: it is not in the list.
	bool remove(EffectInstance& instance);

	// The effects of the effect type stopped (0: all), all let go.
	void clear(unsigned int type);

	// The finished ones let go.
	void purge();

	// Those attached below the root instance moved to the target's list.
	void transfer(INSTANCE_INDEX root, GameObject* target);

	std::list<EffectInstance> list;
};

// The option generic_effect_perf, inverted: the least priority shown.
float Effect_GetDetail();

// The option generic_effect_perf.
float Effect_GetPerfOption();

// The shape files loaded (the last one's result), the mesh factory made and
// handed to the effects runtime.
int Effect_LoadShapes();

// Every effect dropped, the mesh factory released, the shapes unloaded.
void Effect_Shutdown();

// The [Data] effect_shapes files.
void Effect_AddShapeFile(const char* file);
void Effect_ClearShapeFiles();

// The effects of a kind (below 0: all) updated and drawn this frame.
void Effect_DrawList(ICamera* camera, float seconds, int kind);
void Effect_UpdateKind(ICamera* camera, float seconds, int kind);

// Every effect stopped, out of its list and released.
void Effect_RemoveAll();

#endif // LANCER_SPACE_EFFECT_H
