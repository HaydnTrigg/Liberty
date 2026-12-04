#include <math.h>
#include <stdlib.h>

#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <DACOM/DACOM.h>
#include <x86math/Transform.h>

#include "cmn/CliArch.h"
#include "cmn/MaterialLib.h"
#include "cmn/ShapeDB.h"

/*
 * cmn/CliArch.cpp
 *
 * The client objects of the archetypes (Archetype::CliRoot and its derived
 * classes) and their factory, which main.cpp hands to Common's archetype
 * loader.
 */

namespace Archetype
{
	// 'inherit': the object becomes a copy of the other one (of the same
	// class) but keeps its references and gets its own copy of the levels of
	// detail.
	template <class T>
	static void CopyArchetype(T* self, const ICliObj* other)
	{
		const T* src = dynamic_cast<const T*>(other);
		const int refs = self->refCount;
		LodRanges* lods = self->lods;
		*self = *src;
		self->refCount = refs;
		self->lods = lods;
		ArchLod_Copy(&self->lods, src->lods);
	}

	// surface_hit_effects / shield_hit_effects = threshold, effect, effect ...
	static void ReadHitEffect(INI_Reader& ini, std::vector<HitEffect>& effects)
	{
		const float threshold = ini.get_value_float(0);
		effects.push_back(HitEffect());
		HitEffect& effect = effects.back();
		effect.threshold = threshold;
		for (unsigned int i = 1; !ini.is_value_empty(i); i++)
		{
			effect.ids.push_back(ID_String(ini.get_value_string(i)).id);
		}
	}

	// An effect for a hit: one of the last entry whose threshold is not above
	// 'hit' (null below the first threshold).
	static EffectArch* PickHitEffect(const std::vector<HitEffect>& effects, float hit)
	{
		if (effects.empty())
		{
			return nullptr;
		}

		for (size_t i = 0; i < effects.size(); i++)
		{
			if (hit < effects[i].threshold)
			{
				return i != 0 ? effects[i - 1].Pick() : nullptr;
			}
		}
		return effects.back().Pick();
	}

	// A camera angle in degrees, 0 - 90, as radians.
	static float ReadTurnAngle(INI_Reader& ini)
	{
		float angle = ini.get_value_float(0);
		if (angle < 0.0f)
		{
			angle = 0.0f;
		}
		else if (angle > 90.0f)
		{
			angle = 90.0f;
		}
		return angle * MUL_DEG_TO_RAD;
	}

	// A range of two ints; the second is raised to the first if it is lower.
	static void ReadRange(INI_Reader& ini, int& low, int& high, const char* message)
	{
		low = ini.get_value_int(0);
		high = ini.get_value_int(1);
		if (low > high)
		{
			ini.log_link(message);
			high = low;
		}
	}

	//------------------------------------------------------------------------
	// CliRoot
	//------------------------------------------------------------------------

	CliRoot::CliRoot() : lods(nullptr), distanceRender(-1.0f), lodRange(-1.0f), archetype(nullptr), refCount(0), loader(nullptr),
		materialsLoaded(false), active(false), hookedUp(false), hitEffectsLoaded(false), lodsApplied(false)
	{
	}

	CliRoot::~CliRoot()
	{
		ArchLod_Free(&lods);
	}

	void CliRoot::set_archetype(Root* arch)
	{
		archetype = arch;
	}

	void CliRoot::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	void CliRoot::AddRef()
	{
		refCount++;
	}

	void CliRoot::Release()
	{
		if (--refCount == 0)
		{
			unload();
			delete this;
		}
	}

	void CliRoot::ApplyLods(const LodRanges* src)
	{
		if (lods == nullptr)
		{
			lodRange = -1.0f;
		}
		else if (archetype->is_loaded())
		{
			const bool flag = archetype->get_class_type() == SHIP || archetype->get_class_type() == SOLAR;
			ApplyLodsTo(archetype->engineIndex, src, flag);
		}
	}

	void CliRoot::ApplyLodsTo(ARCHETYPE_INDEX arch, const LodRanges* src, bool flag)
	{
		if (lods == nullptr)
		{
			lodRange = -1.0f;
		}
		else
		{
			lodRange = ArchLod_Apply(arch, lods, src, flag);
		}
	}

	void CliRoot::free_resources()
	{
		unload();
	}

	void CliRoot::unload()
	{
		if (materialsLoaded)
		{
			if (loader != nullptr)
			{
				SafeWaitForSingleObject(loader->handle, 60000);
				delete loader;
				loader = nullptr;
				activate();
			}

			for (MaterialLibEntry*& lib : loadedLibs)
			{
				MaterialLib_Release(&lib);
			}
			loadedLibs.clear();

			materialsLoaded = false;
			active = false;
		}

		unload_hit_effects();
		hookedUp = false;
		lodsApplied = false;
	}

	bool CliRoot::read(INI_Reader& ini)
	{
		if (ini.is_value("material_library"))
		{
			const int id = !ini.is_value_empty(2) ? ini.get_value_int(2) : -1;
			materialLibs.push_back(MaterialLibRef(UniqueCacheString(ini.get_value_string()), id));
		}
		else if (ArchLod_ReadValue(ini, &lods))
		{
		}
		else if (ini.is_value("distance_render"))
		{
			distanceRender = ini.get_value_float(0);
		}
		else if (ini.is_value("envmap_material"))
		{
			envmapMaterial = UniqueCacheString(ini.get_value_string());
		}
		else if (ini.is_value("surface_hit_effects"))
		{
			ReadHitEffect(ini, surfaceHitEffects);
		}
		else
		{
			return false;
		}
		return true;
	}

	bool CliRoot::read_lod(INI_Reader& ini)
	{
		return ArchLod_ReadSection(ini, &lods);
	}

	void CliRoot::redefine(const ICliObj* other)
	{
		const CliRoot* src = static_cast<const CliRoot*>(other);

		ArchLod_Copy(&lods, src->lods);
		distanceRender = src->distanceRender;
		ApplyLods(nullptr);
	}

	bool CliRoot::LoadMaterials(bool preload)
	{
		if (!materialsLoaded)
		{
			materialsLoaded = true;

			for (const MaterialLibRef& ref : materialLibs)
			{
				MaterialLibEntry* lib = MaterialLib_Load(ref.file, !preload, ref.id);
				if (lib != nullptr)
				{
					loadedLibs.push_back(lib);
				}
			}

			MaterialLibEntry* lib = MaterialLib_Load(archetype->archName, !preload, -1);
			if (lib != nullptr)
			{
				loadedLibs.push_back(lib);
			}

			if (!preload)
			{
				active = true;
			}
		}
		return true;
	}

	bool CliRoot::InitMaterials(bool preload)
	{
		return LoadMaterials(preload);
	}

	void CliRoot::activate()
	{
		if (!active)
		{
			active = true;
			for (MaterialLibEntry* lib : loadedLibs)
			{
				MaterialLib_Activate(lib);
			}
		}

		if (!hookedUp)
		{
			hookedUp = true;
			if (archetype->is_loaded())
			{
				ShapeDB_HookUpMaterials(archetype->engineIndex);
			}
		}
	}

	void CliRoot::load(bool)
	{
		if (!materialsLoaded && LoadMaterials(false))
		{
			activate();
		}

		if (!hitEffectsLoaded)
		{
			load_hit_effects(false);
		}

		if (!lodsApplied)
		{
			if (archetype->is_loaded())
			{
				ApplyLods(nullptr);
			}
			lodsApplied = true;
		}
	}

	EffectArch* CliRoot::GetHitEffect(float hit) const
	{
		return PickHitEffect(surfaceHitEffects, hit);
	}

	void CliRoot::load_hit_effects(bool param)
	{
		hitEffectsLoaded = true;
		for (HitEffect& effect : surfaceHitEffects)
		{
			effect.Load(param);
		}
	}

	void CliRoot::unload_hit_effects()
	{
		if (hitEffectsLoaded)
		{
			for (HitEffect& effect : surfaceHitEffects)
			{
				effect.Unload();
			}
			hitEffectsLoaded = false;
		}
	}

	//------------------------------------------------------------------------
	// CliShip
	//------------------------------------------------------------------------

	CliShip::CliShip() : cameraOffsetX(0.0f), cameraOffsetY(0.0f), cameraAngularAcceleration(0.07f), cameraAngularSlerpMultiplier(0.04f),
		cameraHorizontalTurnAngle(0.2f), cameraVerticalTurnUpAngle(0.2f), cameraVerticalTurnDownAngle(0.2f),
		cameraTurnLookAheadSlerpAmount(0.5f)
	{
	}

	bool CliShip::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("bay_doors_open_snd"))
		{
			bayDoorsOpenSnd = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("bay_doors_close_snd"))
		{
			bayDoorsCloseSnd = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("cockpit"))
		{
			cockpit = UniqueCacheString(ini.get_value_string());
		}
		else if (ini.is_value("pilot_mesh"))
		{
			pilotMesh = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("camera_offset"))
		{
			cameraOffsetX = ini.get_value_float(0);
			cameraOffsetY = ini.get_value_float(1);
		}
		else if (ini.is_value("camera_angular_slerp_multiplier"))
		{
			cameraAngularSlerpMultiplier = ini.get_value_float(0);
		}
		else if (ini.is_value("camera_angular_acceleration"))
		{
			cameraAngularAcceleration = ini.get_value_float(0);
		}
		else if (ini.is_value("camera_horizontal_turn_angle"))
		{
			cameraHorizontalTurnAngle = ReadTurnAngle(ini);
		}
		else if (ini.is_value("camera_vertical_turn_up_angle"))
		{
			cameraVerticalTurnUpAngle = ReadTurnAngle(ini);
		}
		else if (ini.is_value("camera_vertical_turn_down_angle"))
		{
			cameraVerticalTurnDownAngle = ReadTurnAngle(ini);
		}
		else if (ini.is_value("camera_turn_look_ahead_slerp_amount"))
		{
			cameraTurnLookAheadSlerpAmount = ini.get_value_float(0);
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliShip::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliShip* src = static_cast<const CliShip*>(other);
		bayDoorsOpenSnd = src->bayDoorsOpenSnd;
		bayDoorsCloseSnd = src->bayDoorsCloseSnd;
		cameraAngularSlerpMultiplier = src->cameraAngularSlerpMultiplier;
		cameraAngularAcceleration = src->cameraAngularAcceleration;
		cameraHorizontalTurnAngle = src->cameraHorizontalTurnAngle;
		cameraVerticalTurnUpAngle = src->cameraVerticalTurnUpAngle;
		cameraVerticalTurnDownAngle = src->cameraVerticalTurnDownAngle;
		cameraTurnLookAheadSlerpAmount = src->cameraTurnLookAheadSlerpAmount;
		cameraOffsetX = src->cameraOffsetX;
		cameraOffsetY = src->cameraOffsetY;
	}

	void CliShip::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliSolar
	//------------------------------------------------------------------------

	CliSolar::CliSolar() : shapeName("DEFAULT_TEXTURE"), idsInfo(0), animatedTextures(false)
	{
	}

	bool CliSolar::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("shape_name"))
		{
			shapeName = ini.get_value_string();
		}
		else if (ini.is_value("infocard_ids") || ini.is_value("ids_info"))
		{
			idsInfo = ini.get_value_int(0);
		}
		else if (ini.is_value("open_sound"))
		{
			openSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("close_sound"))
		{
			closeSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("animated_textures"))
		{
			animatedTextures = ini.get_value_bool(0);
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliSolar::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliSolar* src = static_cast<const CliSolar*>(other);
		openSound = src->openSound;
		closeSound = src->closeSound;
	}

	void CliSolar::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliProj
	//------------------------------------------------------------------------

	CliProj::CliProj() : constEffectDelay(0.0f)
	{
	}

	bool CliProj::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("const_effect_delay"))
		{
			constEffectDelay = ini.get_value_float(0);
		}
		else if (ini.is_value("const_effect"))
		{
			constEffect = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("one_shot_sound"))
		{
			oneShotSound = ID_String(ini.get_value_string());
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliProj::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliProj* src = static_cast<const CliProj*>(other);
		constEffectDelay = src->constEffectDelay;
		constEffect = src->constEffect;
	}

	void CliProj::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliMunition
	//------------------------------------------------------------------------

	void CliMunition::load(bool param)
	{
		const bool loaded = materialsLoaded && hitEffectsLoaded;
		CliRoot::load(param);
		if (!loaded)
		{
			LoadHitEffects(param);
		}
	}

	bool CliMunition::read(INI_Reader& ini)
	{
		if (CliProj::read(ini))
		{
		}
		else if (ini.is_value("munition_hit_effect"))
		{
			hitEffectIds.push_back(ID_String(ini.get_value_string()).id);
		}
		else if (ini.is_value("HP_trail_parent"))
		{
			hpTrailParent = CacheString(ini.get_value_string());
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliMunition::redefine(const ICliObj* other)
	{
		CliProj::redefine(other);

		const CliMunition* src = static_cast<const CliMunition*>(other);
		hpTrailParent = src->hpTrailParent;
	}

	void CliMunition::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	void CliMunition::unload()
	{
		UnloadHitEffects();
		CliRoot::unload();
	}

	EffectArch* CliMunition::GetHitEffect() const
	{
		if (hitEffects.empty())
		{
			return nullptr;
		}
		return hitEffects[hitEffects.size() * rand() / (RAND_MAX + 1)];
	}

	//------------------------------------------------------------------------
	// CliAsteroid, CliDynamicAsteroid
	//------------------------------------------------------------------------

	CliAsteroid::CliAsteroid()
	{
	}

	bool CliAsteroid::read(INI_Reader& ini)
	{
		return CliRoot::read(ini);
	}

	void CliAsteroid::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	CliDynamicAsteroid::CliDynamicAsteroid() : hasParticleEffect(false)
	{
	}

	bool CliDynamicAsteroid::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("particle_effect"))
		{
			particleEffect = ini.get_value_string();
			hasParticleEffect = true;
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliDynamicAsteroid::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliEQEngine
	//------------------------------------------------------------------------

	CliEQEngine::CliEQEngine() : insideSoundCone(0), outsideSoundCone(360), outsideConeAttenuation(0.0f), rumblePitchMin(0),
		rumblePitchMax(0), rumbleAttenMin(0), rumbleAttenMax(0), characterPitchMin(0), characterPitchMax(0)
	{
	}

	bool CliEQEngine::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("flame_effect"))
		{
			flameEffect = ID_String(ini.get_value_string(0));
		}
		else if (ini.is_value("trail_effect"))
		{
			trailEffect = ID_String(ini.get_value_string(0));
		}
		else if (ini.is_value("trail_effect_player"))
		{
			trailEffectPlayer = ID_String(ini.get_value_string(0));
		}
		else if (ini.is_value("cruise_disrupt_effect"))
		{
			cruiseDisruptEffect = ID_String(ini.get_value_string(0));
		}
		else if (ini.is_value("inside_sound_cone"))
		{
			insideSoundCone = ini.get_value_int(0);
		}
		else if (ini.is_value("outside_sound_cone"))
		{
			outsideSoundCone = ini.get_value_int(0);
		}
		else if (ini.is_value("outside_cone_attenuation"))
		{
			outsideConeAttenuation = ini.get_value_float(0);
		}
		else if (ini.is_value("rumble_sound"))
		{
			rumbleSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("rumble_pitch_range"))
		{
			ReadRange(ini, rumblePitchMin, rumblePitchMax, "rumble_pitch_range out of order!");
		}
		else if (ini.is_value("rumble_atten_range"))
		{
			ReadRange(ini, rumbleAttenMin, rumbleAttenMax, "rumble_atten_range out of order!");
		}
		else if (ini.is_value("character_start_sound"))
		{
			characterStartSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("character_loop_sound"))
		{
			characterLoopSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("character_pitch_range"))
		{
			ReadRange(ini, characterPitchMin, characterPitchMax, "character_pitch_range out of order!");
		}
		else if (ini.is_value("cruise_start_sound"))
		{
			cruiseStartSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("cruise_loop_sound"))
		{
			cruiseLoopSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("cruise_stop_sound"))
		{
			cruiseStopSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("cruise_disrupt_sound"))
		{
			cruiseDisruptSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("cruise_backfire_sound"))
		{
			cruiseBackfireSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("engine_kill_sound"))
		{
			engineKillSound = ID_String(ini.get_value_string());
		}
		else
		{
			return false;
		}
		return true;
	}

	// As shipped: only the ranges are taken over.
	void CliEQEngine::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliEQEngine* src = static_cast<const CliEQEngine*>(other);
		rumblePitchMin = src->rumblePitchMin;
		rumblePitchMax = src->rumblePitchMax;
		rumbleAttenMin = src->rumbleAttenMin;
		rumbleAttenMax = src->rumbleAttenMax;
		characterPitchMin = src->characterPitchMin;
		characterPitchMax = src->characterPitchMax;
	}

	void CliEQEngine::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliEQShieldGenerator
	//------------------------------------------------------------------------

	CliEQShieldGenerator::CliEQShieldGenerator()
	{
	}

	bool CliEQShieldGenerator::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("shield_collapse_particle"))
		{
			shieldCollapseParticle = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("shield_collapse_sound"))
		{
			shieldCollapseSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("shield_rebuilt_sound"))
		{
			shieldRebuiltSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("shield_hit_effects"))
		{
			ReadHitEffect(ini, shieldHitEffects);
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliEQShieldGenerator::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliEQShieldGenerator* src = static_cast<const CliEQShieldGenerator*>(other);
		shieldCollapseParticle = src->shieldCollapseParticle;
	}

	void CliEQShieldGenerator::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	EffectArch* CliEQShieldGenerator::GetHitEffect(float hit) const
	{
		return PickHitEffect(shieldHitEffects, hit);
	}

	void CliEQShieldGenerator::load_hit_effects(bool param)
	{
		CliRoot::load_hit_effects(param);
		for (HitEffect& effect : shieldHitEffects)
		{
			effect.Load(param);
		}
	}

	void CliEQShieldGenerator::unload_hit_effects()
	{
		CliRoot::unload_hit_effects();
		for (HitEffect& effect : shieldHitEffects)
		{
			effect.Unload();
		}
	}

	//------------------------------------------------------------------------
	// CliEQThruster
	//------------------------------------------------------------------------

	CliEQThruster::CliEQThruster()
	{
	}

	bool CliEQThruster::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("particles"))
		{
			particles = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("hp_particles"))
		{
			hpParticles = CacheString(ini.get_value_string());
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliEQThruster::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliEQThruster* src = static_cast<const CliEQThruster*>(other);
		particles = src->particles;
		hpParticles = src->hpParticles;
	}

	void CliEQThruster::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliEQLauncher, CliEQGun
	//------------------------------------------------------------------------

	CliEQLauncher::CliEQLauncher() : flashRadius(4.0f)
	{
	}

	// The first time (materials and hit effects not loaded yet) the client
	// object of the projectile archetype is loaded too.
	void CliEQLauncher::load(bool param)
	{
		const bool loaded = materialsLoaded && hitEffectsLoaded;
		CliRoot::load(param);
		if (!loaded)
		{
			const Launcher* launcher = static_cast<const Launcher*>(archetype);
			if (!launcher->projectileArchID.IsEmpty())
			{
				Equipment* projectile = GetEquipment(launcher->projectileArchID.get_id());
				if (projectile != nullptr)
				{
					projectile->cliObj->load(param);
				}
			}
		}
	}

	bool CliEQLauncher::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("flash_radius"))
		{
			flashRadius = ini.get_value_float(0);
		}
		else if (ini.is_value("light_anim"))
		{
			lightAnim = ini.get_value_string();
		}
		else if (ini.is_value("flash_particle_name"))
		{
			flashParticleName = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("dry_fire_sound"))
		{
			dryFireSound = ID_String(ini.get_value_string());
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliEQLauncher::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliEQLauncher* src = static_cast<const CliEQLauncher*>(other);
		flashRadius = src->flashRadius;
		lightAnim = src->lightAnim;
		flashParticleName = src->flashParticleName;
	}

	void CliEQLauncher::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	bool CliEQGun::read(INI_Reader& ini)
	{
		if (CliEQLauncher::read(ini))
		{
		}
		else if (ini.is_value("turret_sound"))
		{
			turretSound = ID_String(ini.get_value_string());
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliEQGun::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliEQLight
	//------------------------------------------------------------------------

	CliEQLight::CliEQLight() : color(0.0f, 0.0f, 0.0f), glowColor(0.0f, 0.0f, 0.0f), minColor(0.0f, 0.0f, 0.0f), bulbSize(1.0f),
		glowSize(1.0f), avgDelay(0.0f), blinkDuration(0.3f), intensity(0.0f), flareConeMin(-1.0f), flareConeMax(-1.0f),
		lightsourceCone(180.0f)
	{
	}

	bool CliEQLight::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("color"))
		{
			color = ini.get_vector() / 255.0f;
			if (glowColor.x == 0.0f && glowColor.y == 0.0f && glowColor.z == 0.0f)
			{
				glowColor = color;
			}
		}
		else if (ini.is_value("glow_color"))
		{
			glowColor = ini.get_vector() / 255.0f;
		}
		else if (ini.is_value("min_color"))
		{
			minColor = ini.get_vector() / 255.0f;
		}
		else if (ini.is_value("avg_delay"))
		{
			avgDelay = ini.get_value_float(0);
		}
		else if (ini.is_value("intensity"))
		{
			intensity = ini.get_value_float(0);
		}
		else if (ini.is_value("bulb_size"))
		{
			bulbSize = ini.get_value_float(0);
		}
		else if (ini.is_value("glow_size"))
		{
			glowSize = ini.get_value_float(0);
		}
		else if (ini.is_value("blink_duration"))
		{
			blinkDuration = ini.get_value_float(0);
		}
		else if (ini.is_value("flare_cone"))
		{
			const float inner = ini.get_value_float(0);
			const float outer = ini.get_value_float(1);
			flareConeMin = static_cast<float>(cos(outer * MUL_DEG_TO_RAD));
			flareConeMax = static_cast<float>(cos(inner * MUL_DEG_TO_RAD));
		}
		else if (ini.is_value("lightsource_cone"))
		{
			lightsourceCone = ini.get_value_float(0);
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliEQLight::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliEQLight* src = static_cast<const CliEQLight*>(other);
		color = src->color;
		glowColor = src->glowColor;
		minColor = src->minColor;
		avgDelay = src->avgDelay;
		intensity = src->intensity;
		bulbSize = src->bulbSize;
		glowSize = src->glowSize;
		blinkDuration = src->blinkDuration;
		flareConeMin = src->flareConeMin;
		flareConeMax = src->flareConeMax;
		lightsourceCone = src->lightsourceCone;
	}

	void CliEQLight::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliEQTractor
	//------------------------------------------------------------------------

	CliEQTractor::CliEQTractor()
	{
		color[0] = color[1] = color[2] = 255;
	}

	bool CliEQTractor::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("color"))
		{
			for (unsigned int i = 0; i < 3; i++)
			{
				color[i] = static_cast<unsigned char>(static_cast<int>(ini.get_value_float(i)));
			}
		}
		else if (ini.is_value("operating_effect"))
		{
			operatingEffect = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("tractor_complete_snd"))
		{
			tractorCompleteSnd = ID_String(ini.get_value_string());
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliEQTractor::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliEQTractor* src = static_cast<const CliEQTractor*>(other);
		for (int i = 0; i < 3; i++)
		{
			color[i] = src->color[i];
		}
	}

	void CliEQTractor::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliEQAttachedFX, CliEQInternalFX
	//------------------------------------------------------------------------

	CliEQAttachedFX::CliEQAttachedFX() : useThrottle(false)
	{
	}

	bool CliEQAttachedFX::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("particles"))
		{
			particles = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("use_throttle"))
		{
			useThrottle = ini.get_value_bool(0);
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliEQAttachedFX::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliEQAttachedFX* src = static_cast<const CliEQAttachedFX*>(other);
		particles = src->particles;
		useThrottle = src->useThrottle;
	}

	void CliEQAttachedFX::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	CliEQInternalFX::CliEQInternalFX() : insideSoundCone(360.0f), outsideSoundCone(360.0f), outsideConeAttenuation(0.0f)
	{
	}

	bool CliEQInternalFX::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("use_sound"))
		{
			useSound = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("inside_sound_cone"))
		{
			insideSoundCone = ini.get_value_float(0);
		}
		else if (ini.is_value("outside_sound_cone"))
		{
			outsideSoundCone = ini.get_value_float(0);
		}
		else if (ini.is_value("outside_cone_attenuation"))
		{
			outsideConeAttenuation = ini.get_value_float(0);
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliEQInternalFX::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliEQInternalFX* src = static_cast<const CliEQInternalFX*>(other);
		useSound = src->useSound;
		insideSoundCone = src->insideSoundCone;
		outsideSoundCone = src->outsideSoundCone;
		outsideConeAttenuation = src->outsideConeAttenuation;
	}

	void CliEQInternalFX::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliEQTradeLane
	//------------------------------------------------------------------------

	CliEQTradeLane::CliEQTradeLane() : secsBeforeEnter(1.0f), secsBeforeExit(1.0f), secsBeforeSplash(1.0f), activationStart(600.0f),
		activationEnd(300.0f), spinAccel(25.0f), spinMax(50.0f), effectRefs(0)
	{
	}

	bool CliEQTradeLane::read(INI_Reader& ini)
	{
		static const struct
		{
			const char* name;
			ID_String CliEQTradeLane::*member;
		} effectKeys[] =
		{
			{ "tl_player_enter", &CliEQTradeLane::tlPlayerEnter },
			{ "tl_player_travel", &CliEQTradeLane::tlPlayerTravel },
			{ "tl_player_splash", &CliEQTradeLane::tlPlayerSplash },
			{ "tl_player_exit", &CliEQTradeLane::tlPlayerExit },
			{ "tl_player_disrupt", &CliEQTradeLane::tlPlayerDisrupt },
			{ "tl_ship_enter", &CliEQTradeLane::tlShipEnter },
			{ "tl_ship_travel", &CliEQTradeLane::tlShipTravel },
			{ "tl_ship_splash", &CliEQTradeLane::tlShipSplash },
			{ "tl_ship_exit", &CliEQTradeLane::tlShipExit },
			{ "tl_ship_disrupt", &CliEQTradeLane::tlShipDisrupt },
			{ "tl_ring_active", &CliEQTradeLane::tlRingActive },
			{ "tl_ring_shield", &CliEQTradeLane::tlRingShield },
			{ "tl_ring_tube", &CliEQTradeLane::tlRingTube },
			{ "tl_ring_active_start", &CliEQTradeLane::tlRingActiveStart },
			{ "tl_ring_active_loop", &CliEQTradeLane::tlRingActiveLoop },
			{ "tl_ring_active_end", &CliEQTradeLane::tlRingActiveEnd },
		};
		static const struct
		{
			const char* name;
			float CliEQTradeLane::*member;
		} floatKeys[] =
		{
			{ "secs_before_enter", &CliEQTradeLane::secsBeforeEnter },
			{ "secs_before_exit", &CliEQTradeLane::secsBeforeExit },
			{ "secs_before_splash", &CliEQTradeLane::secsBeforeSplash },
			{ "activation_start", &CliEQTradeLane::activationStart },
			{ "activation_end", &CliEQTradeLane::activationEnd },
			{ "spin_max", &CliEQTradeLane::spinMax },
			{ "spin_accel", &CliEQTradeLane::spinAccel },
		};

		if (CliRoot::read(ini))
		{
			return true;
		}
		for (const auto& key : effectKeys)
		{
			if (ini.is_value(key.name))
			{
				this->*key.member = ID_String(ini.get_value_string());
				return true;
			}
		}
		for (const auto& key : floatKeys)
		{
			if (ini.is_value(key.name))
			{
				this->*key.member = ini.get_value_float(0);
				return true;
			}
		}
		return false;
	}

	// A changed value is reported.
	void CliEQTradeLane::redefine(const ICliObj* other)
	{
		const CliEQTradeLane* src = static_cast<const CliEQTradeLane*>(other);
		if (src == nullptr)
		{
			return;
		}

		CliRoot::redefine(other);

		auto take = [](float& value, float other_value, const char* name)
		{
			if (other_value != value)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %f: '%s' changed to %f.", __FILE__, __LINE__, value, name,
					other_value);
				value = other_value;
			}
		};
		take(spinMax, src->spinMax, "spin_max");
		take(spinAccel, src->spinAccel, "spin_accel");
		take(secsBeforeEnter, src->secsBeforeEnter, "secs_before_enter");
		take(secsBeforeSplash, src->secsBeforeSplash, "secs_before_splash");
		take(secsBeforeExit, src->secsBeforeExit, "secs_before_exit");
	}

	void CliEQTradeLane::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	int CliEQTradeLane::load_effects()
	{
		if (effectRefs == 0)
		{
			// The player's effect, else the ships'.
			const ID_String player[5] = { tlPlayerEnter, tlPlayerTravel, tlPlayerSplash, tlPlayerExit, tlPlayerDisrupt };
			const ID_String ship[5] = { tlShipEnter, tlShipTravel, tlShipSplash, tlShipExit, tlShipDisrupt };
			for (int i = 0; i < 5; i++)
			{
				effects[i] = EffectArch_Find(player[i].id);
				if (effects[i] == nullptr)
				{
					effects[i] = EffectArch_Find(ship[i].id);
				}
				if (effects[i] != nullptr)
				{
					effects[i]->AddRef(false);
				}
			}
		}
		return ++effectRefs;
	}

	int CliEQTradeLane::unload_effects()
	{
		if (--effectRefs == 0)
		{
			for (EffectArch*& effect : effects)
			{
				if (effect != nullptr)
				{
					effect->Release();
					effect = nullptr;
				}
			}
		}
		return effectRefs;
	}

	//------------------------------------------------------------------------
	// CliEQRepairDroid
	//------------------------------------------------------------------------

	bool CliEQRepairDroid::read(INI_Reader& ini)
	{
		if (CliRoot::read(ini))
		{
		}
		else if (ini.is_value("active_effect"))
		{
			activeEffect = ID_String(ini.get_value_string());
		}
		else
		{
			return false;
		}
		return true;
	}

	void CliEQRepairDroid::redefine(const ICliObj* other)
	{
		CliRoot::redefine(other);

		const CliEQRepairDroid* src = static_cast<const CliEQRepairDroid*>(other);
		activeEffect = src->activeEffect;
	}

	void CliEQRepairDroid::copy(const ICliObj* other)
	{
		CopyArchetype(this, other);
	}

	//------------------------------------------------------------------------
	// CliFactory
	//------------------------------------------------------------------------

	template <class T>
	static ICliObj* CreateCliObj()
	{
		T* object = new T;
		object->AddRef();
		return object;
	}

	long CliFactory::create(AClassType type, ICliObj** obj)
	{
		switch (type)
		{
		case SHIP:
			*obj = CreateCliObj<CliShip>();
			break;
		case SOLAR:
			*obj = CreateCliObj<CliSolar>();
			break;
		case MUNITION:
			*obj = CreateCliObj<CliMunition>();
			break;
		case MINE:
		case COUNTER_MEASURE:
			*obj = CreateCliObj<CliProj>();
			break;
		case ASTEROID:
			*obj = CreateCliObj<CliAsteroid>();
			break;
		case DYNAMIC_ASTEROID:
			*obj = CreateCliObj<CliDynamicAsteroid>();
			break;
		case ENGINE:
			*obj = CreateCliObj<CliEQEngine>();
			break;
		case SHIELD:
			*obj = CreateCliObj<CliEQShield>();
			break;
		case SHIELD_GENERATOR:
			*obj = CreateCliObj<CliEQShieldGenerator>();
			break;
		case GUN:
			*obj = CreateCliObj<CliEQGun>();
			break;
		case MINE_DROPPER:
		case COUNTER_MEASURE_DROPPER:
			*obj = CreateCliObj<CliEQLauncher>();
			break;
		case LIGHT:
			*obj = CreateCliObj<CliEQLight>();
			break;
		case THRUSTER:
			*obj = CreateCliObj<CliEQThruster>();
			break;
		case TRACTOR:
			*obj = CreateCliObj<CliEQTractor>();
			break;
		case ATTACHED_FX_EQUIP:
			*obj = CreateCliObj<CliEQAttachedFX>();
			break;
		case INTERNAL_FX_EQUIP:
			*obj = CreateCliObj<CliEQInternalFX>();
			break;
		case TRADE_LANE_EQUIP:
			*obj = CreateCliObj<CliEQTradeLane>();
			break;
		case REPAIR_DROID:
			*obj = CreateCliObj<CliEQRepairDroid>();
			break;
		default:
			*obj = CreateCliObj<CliRoot>();
			break;
		}
		return 0;
	}
}

Archetype::CliFactory cliFactory;
