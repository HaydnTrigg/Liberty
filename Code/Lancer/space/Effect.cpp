#include <Core/Immortal.h>
#include <math.h>
#include <stdlib.h>

#include <vector>

#include <Alchemy/IAlchemy.h>
#include <Common/CacheString.h>
#include <Common/CEqObj.h>
#include <Common/CObject.h>
#include <Common/Heap.h>
#include <Core/TempStr.h>
#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RendComp/ICamera.h>
#include <RP9/RenderPipeline.h>
#include <Shading/IMaterialBatcher.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/EffectArch.h"
#include "cmn/EngineCamera.h"
#include "cmn/FadeToBlack.h"
#include "cmn/OpenGL.h"
#include "cmn/QuadCache.h"
#include "cmn/RenderStates.h"
#include "cmn/ShapeDB.h"
#include "cmn/Timing.h"
#include "cmn/VisEffectArch.h"
#include "space/CliEngine.h"
#include "space/Effect.h"
#include "space/EffectTypes.h"
#include "space/FxMesh.h"
#include "space/GameCamera.h"
#include "space/GameObject.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * space/Effect.cpp
 *
 * The visual effects of space: the lists the shown effects go into each
 * frame (one per effect type), their update and drawing, and the effect
 * classes - the alchemy particle effects, the beams of the guns (drawn
 * together, from the effect shape code_beam) and the camera's flash. Also
 * the effects' shapes (the [Data] effect_shapes files) and the mesh factory
 * the effects runtime is handed.
 *
 * The option generic_effect_perf sets the detail: an effect type whose
 * priority is below it is not made, and a particle effect whose type's
 * priority is below it uses the archetype's generic look.
 */

ShapeMap effectShapes;

// The files of the effects' shapes (main.cpp's [Data] effect_shapes).
static std::vector<UniqueCacheString> shapeFiles;

// The effects of a kind shown this frame, in the order they were added.
struct EffectKindList
{
	// At the end.
	void append(EffectLink* link)
	{
		if (link)
		{
			link->prev = tail;
			link->next = nullptr;
			if (tail)
			{
				tail->next = link;
			}
			else
			{
				head = link;
			}
			tail = link;
			count++;
		}
	}

	void remove(EffectLink* link)
	{
		if (link)
		{
			if (!link->next)
			{
				tail = link->prev;
				if (tail)
				{
					tail->next = nullptr;
				}
				else
				{
					head = nullptr;
				}
			}
			else if (!link->prev)
			{
				head = link->next;
				if (head)
				{
					head->prev = nullptr;
				}
			}
			else
			{
				link->next->prev = link->prev;
				link->prev->next = link->next;
			}
			link->next = nullptr;
			link->prev = nullptr;
		}
		count--;
	}

	int count = 0;
	EffectLink* tail = nullptr;
	EffectLink* head = nullptr;
};

static EffectKindList lists[EFT_NUMTYPES];

// The effect out of its kind's list and its list reference let go.
static void Unlist(Effect* effect)
{
	if (effect->link.effect)
	{
		effect->link.effect = nullptr;
		lists[effect->kind].remove(&effect->link);
		effect->release();
	}
}

// The game's mesh factory, handed to the effects runtime.
static COMPTR<IFxMeshFactory> meshFactory;

// The blocks of the ParticleEffects (Effect::operator new / delete). Made on
// its first use.
static Heap& ParticleHeap()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<Heap> heapStorage(sizeof(ParticleEffect), -1);
	static Heap& heap = heapStorage;
	return heap;
}

// 1 - the option generic_effect_perf: the least priority an effect type
// needs to be made. (A constant initial value: nothing depends on the order
// the units' static objects are made in.)
static float detail = 1.0f;

// The time a beam that did not hit takes to fade out.
static const float beamFadeTime = 0.3f;

// The beams' texture (the effect shape code_beam), looked up by the first
// beam.
static Shape* codeBeam = nullptr;

// The beam effects alive.
static int beamEffects = 0;

// The camera's flash: the time of the fade to white; the camera distances
// it is seen in full / not at all.
static const float cameraFlashTime = 0.4f;
static const float cameraFlashFar = 3000.0f;
static const float cameraFlashNear = 2000.0f;

// ---- The option generic_effect_perf -----------------------------------------

namespace
{
	struct GenericEffectPerf : public PerfOptions::CallbackClass
	{
		GenericEffectPerf() : CallbackClass("generic_effect_perf")
		{
		}

		void apply(float v) override
		{
			detail = 1.0f - v;
		}
	};

	PerfOptions::Registrar genericEffectOption(new GenericEffectPerf, 1483);
}

float Effect_GetDetail()
{
	return detail;
}

float Effect_GetPerfOption()
{
	return 1.0f - detail;
}

// ---- The shapes, the lists ----------------------------------------------------

int Effect_LoadShapes()
{
	int result = 0;
	for (const UniqueCacheString& file : shapeFiles)
	{
		result = effectShapes.load(file, nullptr);
	}
	if (DALib::FxRuntime && meshFactory == nullptr && FxMesh_CreateFactory(meshFactory))
	{
		DALib::FxRuntime->set_mesh_factory(meshFactory);
	}
	return result;
}

void Effect_Shutdown()
{
	Effect_RemoveAll();
	meshFactory.free();
	effectShapes.unload();
	ParticleHeap().Shrink();
}

void Effect_AddShapeFile(const char* file)
{
	shapeFiles.push_back(UniqueCacheString(file));
}

void Effect_ClearShapeFiles()
{
	shapeFiles.clear();
}

void Effect_RemoveAll()
{
	for (EffectKindList& list : lists)
	{
		while (list.tail)
		{
			Effect* effect = list.tail->effect;
			effect->stop();
			Unlist(effect);
		}
	}
}

void Effect_DrawList(ICamera* camera, float seconds, int kind)
{
	if (!GetConfigOption(CONFIG_EFFECTS))
	{
		return;
	}

	glPerspectiveCamera(camera);
	ScopedRenderState zfunc(DALib::Pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
	ScopedRenderState dither(DALib::Pipeline, D3DRS_DITHERENABLE, FALSE);
	QuadCache::SetGroup("effects");

	if (DALib::Alchemy)
	{
		DALib::Alchemy->set_batch_particles(GetConfigOption(CONFIG_BATCH_PARTICLES) ? 1 : 0);
		FxSettings settings;
		settings.useDynamicVB = GetConfigOption(CONFIG_USE_DYN_VB) == 1;
		settings.copyToDynamicVB = GetConfigOption(CONFIG_COPY_TO_DYN_VB) == 1;
		DALib::Alchemy->set_settings(&settings);
	}
	DALib::MaterialBatcher->set_bin_priority(1, -1);

	if (seconds > 0.1f)
	{
		seconds = 0.1f;
	}

	// The alchemy effects.
	if (kind < EFT_CUSTOM_EFFECTS && GetConfigOption(CONFIG_PARTICLES) && DALib::Alchemy && DALib::Alchemy->begin() >= 0)
	{
		if (kind >= 0)
		{
			Effect_UpdateKind(camera, seconds, kind);
		}
		else
		{
			for (int i = 0; i < EFT_CUSTOM_EFFECTS; i++)
			{
				Effect_UpdateKind(camera, seconds, i);
			}
		}
		DALib::Alchemy->end();
	}

	// The beams (collected and drawn at once), the tractor beams, the flash
	// lights.
	if (kind < 0)
	{
		const bool beams = beamEffects && codeBeam;
		if (beams)
		{
			BeamEffect::builder.Reset();
		}
		for (int i = EFT_CODE_PROJ_EFFECT; i <= EFT_FLASHLIGHT; i++)
		{
			Effect_UpdateKind(camera, seconds, i);
		}
		if (beams)
		{
			BeamEffect::draw_batch(camera);
		}
	}

	{
		ScopedRenderState flushZfunc(DALib::Pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		ScopedRenderState zwrite(DALib::Pipeline, D3DRS_ZWRITEENABLE, FALSE);
		QuadCache::Flush(DALib::Pipeline, QuadCache::currentGroupKey);
	}
	DALib::MaterialBatcher->set_bin_sort_order(1, 2);
}

// One kind's effects this frame, the last added first. An effect that is not
// stopped moves with its velocity when it is free; when it is not seen and
// its type does not exist offscreen it is stopped, else it is updated and
// drawn when seen. A stopped or inactive effect leaves the list.
void Effect_UpdateKind(ICamera* camera, float seconds, int kind)
{
	EffectLink* next = lists[kind].tail;
	while (next)
	{
		Effect* effect = next->effect;
		next = next->prev;
		if (!effect->stopped)
		{
			if (effect->instance == -1)
			{
				effect->transform.translation += effect->velocity * seconds;
			}
			const bool seen = effect->update_visibility(seconds, camera);
			if (!EffectType_GetInfo(effect->kind)->exist_offscreen && !seen)
			{
				effect->Effect::stop();
			}
			else if (effect->update(seconds, camera) && seen)
			{
				effect->draw(camera);
			}
			if (effect->stopped || !effect->is_active())
			{
				Unlist(effect);
			}
		}
		else
		{
			Unlist(effect);
		}
	}
}

// ---- Effect -------------------------------------------------------------------

void* Effect::operator new(size_t size)
{
	if (size != sizeof(ParticleEffect))
	{
		return malloc(size);
	}
	return ParticleHeap().Malloc();
}

void Effect::operator delete(void* p, size_t size)
{
	if (size != sizeof(ParticleEffect))
	{
		free(p);
	}
	else
	{
		ParticleHeap().Free(p);
	}
}

Effect::Effect(int kind) : arch(nullptr), thisFrame(false), stopped(false), priority(1.0f), instance(-1), velocity(0.0f, 0.0f, 0.0f),
	refs(1), kind(kind)
{
}

Effect::~Effect()
{
}

int Effect::addref()
{
	return ++refs;
}

int Effect::release()
{
	const int left = --refs;
	if (left <= 0)
	{
		delete this;
	}
	return left;
}

bool Effect::start_effect(EffectArch* effectArch)
{
	if (effectArch)
	{
		if (kind <= 0)
		{
			kind = effectArch->effect_type;
		}
		EffectTypeInfo* info = EffectType_GetInfo(kind);
		if (info)
		{
			priority = info->priority;
		}
	}
	return true;
}

void Effect::add()
{
	if (!link.effect && !stopped)
	{
		link.effect = this;
		lists[kind].append(&link);
		addref();
	}
}

bool Effect::visible(ICamera* camera)
{
	Vector center;
	const float radius = get_sphere(center);
	const Vector view = camera->get_inverse_transform().rotate_translate(center);
	return camera->object_visibility(view, radius) >= VS_PARTIALLY_VISIBLE;
}

void Effect::stop()
{
	add();
	detach();
	stopped = true;
}

void Effect::set_strength(float strength)
{
}

void Effect::attach(IObjRW* object, INSTANCE_INDEX index, const Transform& t)
{
	owner = object;
	instance = index;
	transform = t;
	velocity.set(0.0f, 0.0f, 0.0f);
}

void Effect::set_owner(GameObject* object)
{
	owner.set(object);
}

void Effect::detach()
{
	if (instance == -1)
	{
		return;
	}
	if (!owner.get())
	{
		instance = -1;
		Effect::stop();
		return;
	}

	// The engine instance's user data is its CObject.
	CObject* object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(instance));
	if (object)
	{
		velocity = object->get_velocity();
	}
	else
	{
		velocity.zero();
	}
	Transform world;
	get_world_transform(world);
	instance = -1;
	transform = world;
}

void Effect::get_world_transform(Transform& world) const
{
	if (owner.get() && instance != -1)
	{
		world = DALib::Engine->get_transform(instance) * transform;
	}
	else
	{
		world = transform;
	}
}

Transform Effect::get_world_transform() const
{
	if (owner.get() && instance != -1)
	{
		return DALib::Engine->get_transform(instance) * transform;
	}
	return transform;
}

// ---- ParticleEffect -----------------------------------------------------------

ParticleEffect::ParticleEffect(int kind) : Effect(kind), effect(nullptr), node(nullptr), runTime(-1.0f), shown(false), ownsAlchemy(false),
	ownsArch(false), started(false), lod(1.0f)
{
}

ParticleEffect::~ParticleEffect()
{
	if (ownsAlchemy)
	{
		release_alchemy();
	}
	if (ownsArch && arch)
	{
		arch->Release();
	}
}

void ParticleEffect::release_alchemy()
{
	if (effect)
	{
		effect->remove_nodes(7);
		effect->Release();
		effect = nullptr;
	}
	if (node)
	{
		DALib::Alchemy->remove_node(node);
		node->Release();
		node = nullptr;
	}
}

// Stopped until it has started: no archetype, particles switched off or no
// alchemy stop it. Below the detail setting the archetype's generic look is
// used if its type's generic priority reaches the setting.
bool ParticleEffect::start_effect(EffectArch* effectArch)
{
	stopped = true;
	started = false;
	if (!effectArch)
	{
		GENERAL_WARNING("ParticleEffect::start_effect: archetype invalid (null archetype passed specified)");
		stop();
		return false;
	}
	if (!GetConfigOption(CONFIG_PARTICLES) || !DALib::Alchemy)
	{
		stop();
		return false;
	}

	Effect::start_effect(effectArch);
	EffectTypeInfo* info = EffectType_GetInfo(kind);
	if (!info)
	{
		// As shipped: the look is not set yet - arch is null here unless the
		// effect was started before.
		GENERAL_WARNING(static_cast<const char*>(TempStr("no type info specified for %s", arch->nickname.get_string())));
		stop();
		return false;
	}

	if (info->priority < Effect_GetDetail() && info->generic_priority >= Effect_GetDetail() && effectArch->vis_generic)
	{
		arch = effectArch->vis_generic;
		priority = info->generic_priority;
	}
	else
	{
		arch = effectArch->vis_effect;
		priority = info->priority;
	}
	if (!arch)
	{
		GENERAL_WARNING("ParticleEffect::start_effect: archetype invalid (no visarch specified)");
		stop();
		return false;
	}

	started = true;
	stopped = false;
	runTime = info->run_time;
	radius = info->radius;
	if (is_active())
	{
		add();
	}
	return started;
}

// Its alchemy node and the effect of its look, made once it has started;
// the effect holds a reference to the look.
bool ParticleEffect::create_alchemy()
{
	if (ownsAlchemy)
	{
		return true;
	}
	if (!started)
	{
		return false;
	}

	DACOMDESC desc("FxNode");
	if (DALib::Dacom->CreateInstance(&desc, reinterpret_cast<void**>(&node)) != GR_OK)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: ParticleEffect::start_effect: couldnt create ale.tree for %s",
			__FILE__, __LINE__, arch->nickname.get_string());
		started = false;
		return false;
	}

	arch->AddRef();
	ownsArch = true;
	const GENRESULT result = DALib::FxEffectLibrary->create_effect(node, static_cast<U32>(arch->effect_crc), &effect);
	if (result != GR_OK)
	{
		node->Release();
		node = nullptr;
		if (result == GR_DATA_NOT_FOUND)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: could not find alchemy effect (%s) in file (%s)", __FILE__, __LINE__,
				arch->nickname.get_string(), static_cast<const char*>(arch->alchemy));
			return false;
		}
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR),
			"%s(%d) : *** ERROR: ParticleEffect::start_effect: couldnt create ale.eff (%s) in file (%s) ... Effect is most likely corrupted",
			__FILE__, __LINE__, arch->nickname.get_string(), static_cast<const char*>(arch->alchemy));
		started = false;
		return false;
	}

	IFxNode* root = nullptr;
	DALib::Alchemy->get_root(&root);
	DALib::Alchemy->add_node(root, node);
	root->Release();
	ownsAlchemy = true;
	return true;
}

// Without an alchemy effect stopped as an Effect; with one only listed and
// detached: the effect plays on (its run time at most 1 s) and is told to
// finish.
void ParticleEffect::stop()
{
	if (!effect)
	{
		Effect::stop();
		return;
	}
	add();
	detach();
	if (runTime < 0.0f || runTime > 1.0f)
	{
		runTime = 1.0f;
	}
	effect->remove_nodes(1);
}

float ParticleEffect::get_sphere(Vector& center)
{
	const Transform world = get_world_transform();
	center = world.get_position();
	return radius;
}

// Shown only with particles switched on. A ship's or solar's not when it is
// wholly cloaked; with the camera in a nebula only in that nebula (or
// anywhere, unless the camera is deep in it) and within its fade distance.
// Then, at or above the detail setting: its bounding sphere in front of the
// near plane, nearer than its type's draw distance (pbubble, by the detail),
// its level of detail found and within the camera's side planes. Otherwise
// it keeps what it was.
bool ParticleEffect::update_visibility(float seconds, ICamera* camera)
{
	if (!GetConfigOption(CONFIG_PARTICLES))
	{
		return false;
	}

	IObjRW* object = owner.get();
	if (object)
	{
		GameObject* gameObject = static_cast<GameObject*>(object);
		if (gameObject->kind == OBJDB_SHIP || gameObject->kind == OBJDB_SOLAR)
		{
			CEqObj* eqobj = CEqObj::cast(gameObject->cobj);
			if (eqobj && eqobj->get_cloak_percentage() >= 1.0f)
			{
				return false;
			}
			if (cameraNebula)
			{
				float immersion = 0.0f;
				INebula* zone = gameObject->get_zone(&immersion);
				if (!zone)
				{
					if (cameraNebulaState == NEBULA_INSIDE)
					{
						return false;
					}
				}
				else if (zone != cameraNebula)
				{
					return false;
				}
				else
				{
					Transform world;
					get_world_transform(world);
					if ((world.translation - camera->get_position()).magnitude_squared() > cameraNebulaFadeSq)
					{
						return false;
					}
				}
			}
		}
	}

	if (priority >= Effect_GetDetail())
	{
		Vector center;
		const float sphere = get_sphere(center);
		const Vector view = camera->get_inverse_transform().rotate_translate(center);
		const float depth = -view.z;
		if (depth + sphere > camera->get_znear())
		{
			const EffectTypeInfo* info = EffectType_GetInfo(kind);
			const float distance = (info->pbubble[1] - info->pbubble[0]) * (1.0f - Effect_GetDetail()) + info->pbubble[0];
			if (depth - sphere < distance)
			{
				if (GetConfigOption(CONFIG_ALCHEMY_LOD))
				{
					if (!VisEffectArch_GetLodScale(kind, camera, depth, &lod))
					{
						lod = 0.0f;
						return shown;
					}
				}
				const EngineCamera* engineCamera = static_cast<const EngineCamera*>(camera);
				shown = sphere >= fabsf(view.x) * engineCamera->right.x + view.z * engineCamera->right.z &&
					sphere >= fabsf(view.y) * engineCamera->top.y + view.z * engineCamera->top.z;
			}
		}
	}
	return shown;
}

// Nothing with particles switched off (false) or the game suspended (true).
// Stopped when it has not started, when its run time runs out or when its
// alchemy effect is done. Unless its type updates offscreen it runs only
// while shown; its alchemy objects (made the first time) then take its world
// transform, its level of detail and the time.
bool ParticleEffect::update(float seconds, ICamera* camera)
{
	if (!GetConfigOption(CONFIG_PARTICLES))
	{
		return false;
	}
	if (Timing_IsGameSuspended())
	{
		return true;
	}

	if (!started || (runTime > 0.0f && (runTime -= seconds) <= 0.0f) || (ownsAlchemy && effect->lacks_nodes(4)))
	{
		Effect::stop();
		return false;
	}

	EffectTypeInfo* info = EffectType_GetInfo(kind);
	if (!info)
	{
		GENERAL_WARNING("effect shouldnt have gotten created w/o type info");
		return false;
	}

	if (!info->update_offscreen && !shown)
	{
		return false;
	}
	if (!create_alchemy())
	{
		stop();
		return false;
	}
	if (effect)
	{
		Transform world = get_world_transform();
		set_lod(lod);
		effect->set_transform(0, &world);
		effect->update_transforms(0.0f);
		effect->update(seconds);
	}
	return true;
}

bool ParticleEffect::draw(ICamera* camera)
{
	shown = false;
	if (!GetConfigOption(CONFIG_PARTICLES))
	{
		return false;
	}
	if (effect)
	{
		effect->draw(camera);
	}
	return true;
}

void ParticleEffect::set_strength(float strength)
{
	if (effect)
	{
		if (strength < 0.0f)
		{
			strength = 0.0f;
		}
		else if (strength > 1.0f)
		{
			strength = 1.0f;
		}
		effect->set_sparam(strength);
	}
}

void ParticleEffect::set_lod(float level)
{
	if (effect)
	{
		if (level < 0.0f)
		{
			level = 0.0f;
		}
		else if (level > 1.0f)
		{
			level = 1.0f;
		}
		effect->set_lod(level);
	}
	else
	{
		GENERAL_WARNING("Trying to set LOD on effect that does not exist - ADO");
	}
}

// ---- CameraParticles ------------------------------------------------------------

CameraParticles::CameraParticles() : Effect(EFT_CODE_PROJ_EFFECT), timeLeft(cameraFlashTime * 2.0f), closeBy(true), camera(nullptr)
{
}

float CameraParticles::get_sphere(Vector& center)
{
	center.set(0.0f, 0.0f, 0.0f);
	return 100.0f;
}

// The current camera's distance: within the near distance the flash is
// full, beyond the far one there is none (false), in between it is shorter.
// The screen fades to white.
bool CameraParticles::start_effect(EffectArch* effectArch)
{
	Transform world;
	get_world_transform(world);
	camera = GetCurrentCamera();
	if (camera)
	{
		const float distance = (camera->get_position() - world.get_position()).magnitude();
		const float t = (distance - cameraFlashNear) / (cameraFlashFar - cameraFlashNear);
		closeBy = t <= 0.0f;
		if (!closeBy)
		{
			if (t > 1.0f)
			{
				return false;
			}
			timeLeft *= t;
		}
	}
	add();
	FadeToBlack_FadeOutTo(Vector(1.0f, 1.0f, 1.0f), cameraFlashTime);
	return Effect::start_effect(effectArch);
}

bool CameraParticles::update_visibility(float seconds, ICamera* camera)
{
	return true;
}

// For another camera than its own the flash's time starts again. Once the
// screen is white or the time has run out the screen fades back in (from
// full white when the camera was close by) and it stops.
bool CameraParticles::update(float seconds, ICamera* camera)
{
	if (this->camera && this->camera != camera)
	{
		timeLeft = cameraFlashTime * 2.0f;
	}
	bool done = FadeToBlack_IsDone();
	if (!done && timeLeft > 0.0f)
	{
		timeLeft -= seconds;
		done = timeLeft <= 0.0f;
	}
	if (done)
	{
		FadeToBlack_FadeInFrom(Vector(1.0f, 1.0f, 1.0f), cameraFlashTime, closeBy);
		Effect::stop();
	}
	return !done;
}

bool CameraParticles::draw(ICamera* camera)
{
	return true;
}

// ---- EngineTrailEffect ------------------------------------------------------------

float EngineTrailEffect::get_sphere(Vector& center)
{
	float r = strength * radius;
	if (r < 10.0f)
	{
		r = 10.0f;
	}
	const Transform world = get_world_transform();
	center = world.get_position();
	return r;
}

// While its level of detail is above 0 it counts as shown, the level running
// down at half a unit per second.
bool EngineTrailEffect::update_visibility(float seconds, ICamera* camera)
{
	const float fade = lod;
	shown = ParticleEffect::update_visibility(seconds, camera);
	if (!shown && fade > 0.0f)
	{
		float value = fade - seconds * 0.5f;
		if (value < 0.0f)
		{
			value = 0.0f;
		}
		lod = value;
		shown = true;
	}
	return shown;
}

void EngineTrailEffect::set_strength(float s)
{
	strength = s;
	ParticleEffect::set_strength(s);
}

// ---- BeamEffect ---------------------------------------------------------------------

PrimitiveBuilder BeamEffect::builder;

BeamEffect::BeamEffect(int kind) : Effect(kind), beamArch(nullptr), shown(false), hit(false), player(false), playerShot(false),
	radius(50.0f), elapsed(-1.0f), fading(-1.0f), passTime(0.1f)
{
	beamEffects++;
}

BeamEffect::~BeamEffect()
{
	beamEffects--;
}

// The archetype's beam look (none: false); listed as a projectile effect.
// The first beam looks up the shape code_beam - without it the beam stops.
bool BeamEffect::start_effect(EffectArch* effectArch)
{
	beamArch = effectArch->vis_beam;
	if (!beamArch)
	{
		return false;
	}

	kind = EFT_CODE_PROJ_EFFECT;
	EffectTypeInfo* info = EffectType_GetInfo(kind);
	if (info)
	{
		priority = info->priority;
	}
	stopped = false;
	add();
	if (!codeBeam)
	{
		codeBeam = effectShapes.find_shape("code_beam");
		if (!codeBeam)
		{
			GENERAL_WARNING("texture ( code_beam ) for BeamEffect not found");
			Effect::stop();
			return false;
		}
	}
	return true;
}

// A beam that hit stops as an Effect; one that did not is only listed and
// detached: it fades out.
void BeamEffect::stop()
{
	if (hit)
	{
		Effect::stop();
		return;
	}
	add();
	detach();
	if (fading < 0.0f || fading > beamFadeTime)
	{
		fading = beamFadeTime;
	}
}

// Only once the beams' texture is found; below the detail setting it stops.
// ParticleEffect's tests without the level of detail.
bool BeamEffect::update_visibility(float seconds, ICamera* camera)
{
	if (codeBeam)
	{
		if (priority >= Effect_GetDetail())
		{
			Vector center;
			const float sphere = get_sphere(center);
			const Vector view = camera->get_inverse_transform().rotate_translate(center);
			const float depth = -view.z;
			if (depth + sphere > camera->get_znear())
			{
				const EffectTypeInfo* info = EffectType_GetInfo(kind);
				const float distance = (info->pbubble[1] - info->pbubble[0]) * (1.0f - Effect_GetDetail()) + info->pbubble[0];
				if (depth - sphere < distance)
				{
					const EngineCamera* engineCamera = static_cast<const EngineCamera*>(camera);
					shown = sphere >= fabsf(view.x) * engineCamera->right.x + view.z * engineCamera->right.z &&
						sphere >= fabsf(view.y) * engineCamera->top.y + view.z * engineCamera->top.z;
				}
			}
		}
		else
		{
			Effect::stop();
		}
	}
	return shown;
}

// Unless the game is suspended its time runs on (from 0 the first frame)
// and a fading beam's fade runs down; at its end the beam stops.
bool BeamEffect::update(float seconds, ICamera* camera)
{
	if (!GetConfigOption(CONFIG_PARTICLES))
	{
		return false;
	}
	if (!Timing_IsGameSuspended())
	{
		if (elapsed >= 0.0f)
		{
			elapsed += seconds;
		}
		else
		{
			elapsed = 0.0f;
		}
		if (fading > 0.0f)
		{
			fading -= seconds;
			if (fading <= 0.0f)
			{
				Effect::stop();
				return false;
			}
		}
	}
	return true;
}

// The code_beam texture modulated by the vertex colours, no culling, depth
// tested but not written, added to the screen, unlit, in the camera's frame.
void BeamEffect::draw_batch(ICamera* camera)
{
	IRenderPipeline* rp = DALib::Pipeline;
	rp->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
	set_texture_stage_states(rp, 0, modulate_stage_states);
	set_texture_stage_states(rp, 1, disabled_stage_states);
	set_render_states(rp, vertex_color_states);
	rp->set_texture_stage_texture(0, codeBeam->get_rp_handle(0));
	rp->set_render_state(D3DRS_CLIPPING, TRUE);
	rp->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);
	rp->set_render_state(D3DRS_ZENABLE, TRUE);
	rp->set_render_state(D3DRS_ZWRITEENABLE, FALSE);
	rp->set_render_state(D3DRS_ALPHABLENDENABLE, TRUE);
	rp->set_render_state(D3DRS_SRCBLEND, D3DBLEND_ONE);
	rp->set_render_state(D3DRS_DESTBLEND, D3DBLEND_ONE);
	U32 lighting;
	rp->get_render_state(D3DRS_LIGHTING, &lighting);
	rp->set_render_state(D3DRS_LIGHTING, FALSE);
	rp->set_modelview(camera->get_inverse_transform());

	builder.SetPipeline(rp);
	builder.EndIndexed();
	builder.SetPipeline(nullptr);

	rp->set_render_state(D3DRS_LIGHTING, lighting);
	rp->set_render_state(D3DRS_ALPHABLENDENABLE, FALSE);
	rp->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
	rp->set_render_state(D3DRS_CULLMODE, D3DCULL_CW);
	set_render_states(rp, no_vertex_color_states);
}

// Into the batch: how far it has travelled (its time over the pass time, at
// most 1) and how faded it is (none left: not drawn). A spear or a bolt; a
// beam that hit or has not moved yet as a spear at its start.
bool BeamEffect::draw(ICamera* camera)
{
	shown = false;
	if (!GetConfigOption(CONFIG_PARTICLES))
	{
		return false;
	}

	Transform world;
	get_world_transform(world);
	float travelled = 1.0f;
	if (elapsed < passTime)
	{
		travelled = elapsed / passTime;
	}
	float fade = 1.0f;
	if (fading > 0.0f)
	{
		fade = fading / beamFadeTime;
		if (fade <= 0.0f)
		{
			return false;
		}
	}

	if (!hit && travelled != 0.0f)
	{
		switch (beamArch->type)
		{
		case 0:
			draw_spear(world, travelled, fade);
			break;
		case 1:
			draw_bolt(world, travelled, fade);
			break;
		}
		return true;
	}
	draw_spear(world, 0.0f, fade);
	return true;
}

// The part of code_beam a beam's head (across) or trail (down) uses: the
// first range for texture type 1 (a ball head, a thin trail), else the
// second.
static void TextureRange(int type, float a0, float a1, float b0, float b1, float& from, float& to)
{
	if (type == 1)
	{
		from = a0;
		to = a1;
	}
	else
	{
		from = b0;
		to = b1;
	}
}

// A spear beam: its head a fan of four triangles round its centre, its trail
// eight triangles from the centre to its tip ahead and its tail behind
// (further out as it travels) and its core width either side; both faded.
// Not moved yet, the player's own shot seen from outside is as wide as the
// flash.
bool BeamEffect::draw_spear(const Transform& world, float travelled, float fade)
{
	float width = beamArch->core_width;
	if (travelled == 0.0f && playerShot && !Space_IsInside())
	{
		width = beamArch->flash_size;
	}
	float head = beamArch->head_width;
	if (head < width)
	{
		head = width;
	}
	const float tip = beamArch->tip_length - width;
	const float tail = beamArch->tail_length - width;

	const Vector coreX(width, 0.0f, 0.0f);
	const Vector coreY(0.0f, width, 0.0f);
	const Vector headX(head, 0.0f, 0.0f);
	const Vector headY(0.0f, head, 0.0f);
	const Vector front(0.0f, 0.0f, -(tip * travelled + width));
	const Vector back(0.0f, 0.0f, tail * travelled + width);
	const Vector center(world.get_position());
	const Vector cx(world * coreX);
	const Vector cnx(world * -coreX);
	const Vector cy(world * coreY);
	const Vector cny(world * -coreY);
	const Vector hx(world * headX);
	const Vector hnx(world * -headX);
	const Vector hy(world * headY);
	const Vector hny(world * -headY);
	const Vector f(world * front);
	const Vector b(world * back);

	float u0, u1;
	TextureRange(beamArch->head_texture, 0.0f, 0.5f, 0.5f, 1.0f, u0, u1);
	const float middle = (u0 + u1) * 0.5f;
	float t0, t1;
	TextureRange(beamArch->trail_texture, 0.0f, 0.45f, 0.55f, 1.0f, t0, t1);
	const float headBrightness = fade * beamArch->head_brightness;
	const float trailBrightness = fade * beamArch->trail_brightness;

	builder.Color3f(headBrightness * beamArch->core_color.x, headBrightness * beamArch->core_color.y, headBrightness * beamArch->core_color.z);
	builder.TexCoord2f(0.75f, middle);
	const U16 c = builder.Vertex3f(center.x, center.y, center.z);
	builder.Color3f(headBrightness * beamArch->outter_color.x, headBrightness * beamArch->outter_color.y, headBrightness * beamArch->outter_color.z);
	builder.TexCoord2f(0.5f, u0);
	const U16 ihx = builder.Vertex3f(hx.x, hx.y, hx.z);
	builder.TexCoord2f(0.5f, u1);
	const U16 ihy = builder.Vertex3f(hy.x, hy.y, hy.z);
	builder.TexCoord2f(1.0f, u1);
	const U16 ihnx = builder.Vertex3f(hnx.x, hnx.y, hnx.z);
	builder.TexCoord2f(1.0f, u0);
	const U16 ihny = builder.Vertex3f(hny.x, hny.y, hny.z);

	builder.Color3f(trailBrightness * beamArch->core_color.x, trailBrightness * beamArch->core_color.y, trailBrightness * beamArch->core_color.z);
	builder.TexCoord2f(0.0f, t0);
	const U16 tc = builder.Vertex3f(center.x, center.y, center.z);
	builder.Color3f(trailBrightness * beamArch->tip_color.x, trailBrightness * beamArch->tip_color.y, trailBrightness * beamArch->tip_color.z);
	builder.TexCoord2f(0.25f, t1);
	const U16 itip = builder.Vertex3f(f.x, f.y, f.z);
	builder.Color3f(trailBrightness * beamArch->tail_color.x, trailBrightness * beamArch->tail_color.y, trailBrightness * beamArch->tail_color.z);
	builder.TexCoord2f(0.25f, t1);
	const U16 itail = builder.Vertex3f(b.x, b.y, b.z);
	builder.Color3f(trailBrightness * beamArch->outter_color.x, trailBrightness * beamArch->outter_color.y, trailBrightness * beamArch->outter_color.z);
	builder.TexCoord2f(0.25f, t0);
	const U16 icx = builder.Vertex3f(cx.x, cx.y, cx.z);
	const U16 icnx = builder.Vertex3f(cnx.x, cnx.y, cnx.z);
	const U16 icy = builder.Vertex3f(cy.x, cy.y, cy.z);
	const U16 icny = builder.Vertex3f(cny.x, cny.y, cny.z);

	builder.IndexTriangle(c, ihx, ihy);
	builder.IndexTriangle(c, ihnx, ihy);
	builder.IndexTriangle(c, ihnx, ihny);
	builder.IndexTriangle(c, ihx, ihny);
	builder.IndexTriangle(tc, itip, icx);
	builder.IndexTriangle(tc, itip, icnx);
	builder.IndexTriangle(tc, itip, icy);
	builder.IndexTriangle(tc, itip, icny);
	builder.IndexTriangle(tc, itail, icx);
	builder.IndexTriangle(tc, itail, icnx);
	builder.IndexTriangle(tc, itail, icy);
	builder.IndexTriangle(tc, itail, icny);
	return true;
}

// A bolt beam: the head as the spear's (its texture coordinates turned); the
// trail a cone from the centre to the tip ahead, a tube of the core width
// back over the core length and a cone on to the tail behind (the lengths at
// least 0, further out as it travels); both faded. Not moved yet it is as
// wide as the flash.
bool BeamEffect::draw_bolt(const Transform& world, float travelled, float fade)
{
	float width = beamArch->core_width;
	if (travelled == 0.0f)
	{
		width = beamArch->flash_size;
	}
	float head = beamArch->head_width;
	if (head < width)
	{
		head = width;
	}
	float tip = beamArch->tip_length - width;
	float tail = beamArch->tail_length - width;
	float core = beamArch->core_length;
	if (tip < 0.0f)
	{
		tip = 0.0f;
	}
	if (tail < 0.0f)
	{
		tail = 0.0f;
	}
	if (core < 0.0f)
	{
		core = 0.0f;
	}

	const Vector coreX(width, 0.0f, 0.0f);
	const Vector coreY(0.0f, width, 0.0f);
	const Vector headX(head, 0.0f, 0.0f);
	const Vector headY(0.0f, head, 0.0f);
	const Vector offset(0.0f, 0.0f, core * travelled);
	const Vector front(0.0f, 0.0f, -(tip * travelled + width));
	const Vector back(0.0f, 0.0f, tail * travelled + width);
	const Vector center(world.get_position());
	const Vector cx(world * coreX);
	const Vector cnx(world * -coreX);
	const Vector cy(world * coreY);
	const Vector cny(world * -coreY);
	const Vector hx(world * headX);
	const Vector hnx(world * -headX);
	const Vector hy(world * headY);
	const Vector hny(world * -headY);
	const Vector f(world * front);
	const Vector b(world * (back + offset));
	const Vector o(world * offset);
	const Vector ox(world * (coreX + offset));
	const Vector onx(world * (-coreX + offset));
	const Vector oy(world * (coreY + offset));
	const Vector ony(world * (-coreY + offset));

	float u0, u1;
	TextureRange(beamArch->head_texture, 0.0f, 0.5f, 0.5f, 1.0f, u0, u1);
	const float middle = (u0 + u1) * 0.5f;
	float t0, t1;
	TextureRange(beamArch->trail_texture, 0.0f, 0.45f, 0.55f, 1.0f, t0, t1);
	const float headBrightness = fade * beamArch->head_brightness;
	const float trailBrightness = fade * beamArch->trail_brightness;

	builder.Color3f(headBrightness * beamArch->core_color.x, headBrightness * beamArch->core_color.y, headBrightness * beamArch->core_color.z);
	builder.TexCoord2f(0.75f, middle);
	const U16 c = builder.Vertex3f(center.x, center.y, center.z);
	builder.Color3f(headBrightness * beamArch->outter_color.x, headBrightness * beamArch->outter_color.y, headBrightness * beamArch->outter_color.z);
	builder.TexCoord2f(0.5f, u0);
	const U16 ihx = builder.Vertex3f(hx.x, hx.y, hx.z);
	builder.TexCoord2f(1.0f, u0);
	const U16 ihy = builder.Vertex3f(hy.x, hy.y, hy.z);
	builder.TexCoord2f(1.0f, u1);
	const U16 ihnx = builder.Vertex3f(hnx.x, hnx.y, hnx.z);
	builder.TexCoord2f(0.5f, u1);
	const U16 ihny = builder.Vertex3f(hny.x, hny.y, hny.z);

	builder.Color3f(trailBrightness * beamArch->core_color.x, trailBrightness * beamArch->core_color.y, trailBrightness * beamArch->core_color.z);
	builder.TexCoord2f(0.0f, t1);
	const U16 tc = builder.Vertex3f(center.x, center.y, center.z);
	builder.Color3f(trailBrightness * beamArch->tip_color.x, trailBrightness * beamArch->tip_color.y, trailBrightness * beamArch->tip_color.z);
	builder.TexCoord2f(0.25f, t0);
	const U16 itip = builder.Vertex3f(f.x, f.y, f.z);
	builder.Color3f(trailBrightness * beamArch->outter_color.x, trailBrightness * beamArch->outter_color.y, trailBrightness * beamArch->outter_color.z);
	builder.TexCoord2f(0.25f, t1);
	const U16 icx = builder.Vertex3f(cx.x, cx.y, cx.z);
	const U16 icnx = builder.Vertex3f(cnx.x, cnx.y, cnx.z);
	const U16 icy = builder.Vertex3f(cy.x, cy.y, cy.z);
	const U16 icny = builder.Vertex3f(cny.x, cny.y, cny.z);
	builder.Color3f(trailBrightness * beamArch->sec_core_color.x, trailBrightness * beamArch->sec_core_color.y,
		trailBrightness * beamArch->sec_core_color.z);
	builder.TexCoord2f(0.0f, t0);
	const U16 io = builder.Vertex3f(o.x, o.y, o.z);
	builder.Color3f(trailBrightness * beamArch->tail_color.x, trailBrightness * beamArch->tail_color.y, trailBrightness * beamArch->tail_color.z);
	builder.TexCoord2f(0.25f, t1);
	const U16 itail = builder.Vertex3f(b.x, b.y, b.z);
	builder.Color3f(trailBrightness * beamArch->sec_outter_color.x, trailBrightness * beamArch->sec_outter_color.y,
		trailBrightness * beamArch->sec_outter_color.z);
	builder.TexCoord2f(0.25f, t0);
	const U16 iox = builder.Vertex3f(ox.x, ox.y, ox.z);
	const U16 ionx = builder.Vertex3f(onx.x, onx.y, onx.z);
	const U16 ioy = builder.Vertex3f(oy.x, oy.y, oy.z);
	const U16 iony = builder.Vertex3f(ony.x, ony.y, ony.z);

	builder.IndexTriangle(c, ihx, ihy);
	builder.IndexTriangle(c, ihnx, ihy);
	builder.IndexTriangle(c, ihnx, ihny);
	builder.IndexTriangle(c, ihx, ihny);
	builder.IndexTriangle(tc, itip, icx);
	builder.IndexTriangle(tc, itip, icnx);
	builder.IndexTriangle(tc, itip, icy);
	builder.IndexTriangle(tc, itip, icny);
	builder.IndexQuad(tc, io, iox, icx);
	builder.IndexQuad(tc, io, ionx, icnx);
	builder.IndexQuad(tc, io, ioy, icy);
	builder.IndexQuad(tc, io, iony, icny);
	builder.IndexTriangle(io, itail, iox);
	builder.IndexTriangle(io, itail, ionx);
	builder.IndexTriangle(io, itail, ioy);
	builder.IndexTriangle(io, itail, iony);
	return true;
}

// The time the beam takes to pass at that speed: its core, its tail and 7.5
// more (50 without its look).
void BeamEffect::set_speed(float speed)
{
	if (beamArch)
	{
		passTime = (beamArch->core_length + beamArch->tail_length + 7.5f) / speed;
	}
	else
	{
		passTime = 50.0f / speed;
	}
}

void BeamEffect::set_hit(bool hitSomething, bool hitPlayer)
{
	hit = hitSomething;
	player = hitPlayer;
}
