#pragma once

#ifndef LANCER_CMN_CLIARCH_H
#define LANCER_CMN_CLIARCH_H

#include <vector>

#include <Common/Archetype.h>
#include <Common/CacheString.h>
#include <Common/ID_String.h>
#include <Common/TString.h>
#include <x86math/3dMath.h>

#include "cmn/ArchLod.h"
#include "cmn/EffectArch.h"

/*
 * cmn/CliArch.h
 *
 * The client's side of the archetypes. Common.dll's archetype loader asks the
 * client's factory (Archetype::CliFactory, an Archetype::ICliObjFactory of
 * <Common/Archetype.h>) for a client object of every archetype it reads and
 * keeps it in Archetype::Root::cliObj. The client object reads the ini values
 * the server does not know (material libraries, sounds, effects, camera
 * values ...), copies them for 'inherit', and loads and frees the client's
 * resources of the archetype: material libraries, levels of detail, hit
 * effects. Common reaches the objects only through Archetype::ICliObj; the
 * slots that follow it (the destructor, activate ...) and the members are the
 * client's own. The class names are the original ones; the members are named
 * after the ini keys they are read from (defaults in parentheses).
 */

class INI_Reader;
struct MaterialLibEntry;

namespace Archetype
{
	// A hit effect: above the hit value 'threshold' one of the effects is
	// chosen at random (surface_hit_effects / shield_hit_effects = value,
	// effect, effect ...).
	struct HitEffect
	{
		// One of the loaded effects at random (null: none).
		EffectArch* Pick() const;

		// Finds and references the effects ('param' goes to EffectArch::AddRef).
		void Load(bool param);

		void Unload();

		float threshold;
		std::vector<unsigned int> ids;			// the effects' nicknames (CreateID)
		std::vector<EffectArch*> effects;		// the loaded effects (Load)
	};

	// material_library = file [, id].
	struct MaterialLibRef
	{
		MaterialLibRef(const UniqueCacheString& file, int id) : file(file), id(id)
		{
		}

		UniqueCacheString file;
		int id;									// -1: none
	};

	// The thread CliRoot::unload waits for. The client never makes one (the
	// member is only cleared, waited for and deleted).
	struct CliLoadThread
	{
		virtual void run() = 0;

		virtual ~CliLoadThread()
		{
		}

		int unknown04;
		HANDLE handle;							// waited for (60 s)
	};

	// The base of every client archetype object.
	struct CliRoot : public ICliObj
	{
		CliRoot();
		virtual ~CliRoot();

		void AddRef() override;

		// Unloads and deletes the object with the last reference.
		void Release() override;

		bool read(INI_Reader& ini) override;
		bool read_lod(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void set_archetype(Root* arch) override;
		void free_resources() override;

		// 'inherit': everything but the references.
		void copy(const ICliObj* other) override;

		// The materials, the hit effects and the levels of detail.
		void load(bool param) override;

		// The materials activated and hooked up to the archetype.
		virtual void activate();

		virtual void unload();
		virtual void load_hit_effects(bool param);
		virtual void unload_hit_effects();

		// Hands the levels of detail to the archetype's parts if it is loaded
		// ('src': the switch distances of every entry; null: keep them).
		void ApplyLods(const LodRanges* src);

		void ApplyLodsTo(ARCHETYPE_INDEX arch, const LodRanges* src, bool flag);

		// The material libraries (material_library, then the archetype's
		// file); 'preload' leaves them inactive. Always true.
		bool LoadMaterials(bool preload);
		bool InitMaterials(bool preload);

		// An effect for a hit: one of the last entry whose threshold is not
		// above 'hit' (null below the first threshold).
		EffectArch* GetHitEffect(float hit) const;

		LodRanges* lods;						// LODranges / [LOD] sections
		float distanceRender;					// distance_render (-1)
		float lodRange;							// the largest switch distance (-1)
		CacheString envmapMaterial;				// envmap_material
		Root* archetype;						// set_archetype
		int refCount;
		CliLoadThread* loader;
		std::vector<MaterialLibRef> materialLibs;	// material_library
		std::vector<MaterialLibEntry*> loadedLibs;	// LoadMaterials
		std::vector<HitEffect> surfaceHitEffects;	// surface_hit_effects
		bool materialsLoaded;					// LoadMaterials
		bool active;							// activate (the materials)
		bool hookedUp;							// activate (the archetype's material hookups)
		bool hitEffectsLoaded;					// load_hit_effects
		bool lodsApplied;						// load
	};

	struct CliShip : public CliRoot
	{
		CliShip();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		int unknown54;							// not initialised, only copied
		ID_String bayDoorsOpenSnd;				// bay_doors_open_snd
		ID_String bayDoorsCloseSnd;				// bay_doors_close_snd
		CacheString cockpit;					// cockpit
		ID_String pilotMesh;					// pilot_mesh
		float cameraOffsetX;					// camera_offset (0, 0)
		float cameraOffsetY;
		float cameraAngularAcceleration;		// camera_angular_acceleration (0.07)
		float cameraAngularSlerpMultiplier;		// camera_angular_slerp_multiplier (0.04)
		float cameraHorizontalTurnAngle;		// camera_horizontal_turn_angle (radians, 0.2)
		float cameraVerticalTurnUpAngle;		// camera_vertical_turn_up_angle (0.2)
		float cameraVerticalTurnDownAngle;		// camera_vertical_turn_down_angle (0.2)
		float cameraTurnLookAheadSlerpAmount;	// camera_turn_look_ahead_slerp_amount (0.5)
	};

	struct CliSolar : public CliRoot
	{
		CliSolar();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		ID_String openSound;					// open_sound
		ID_String closeSound;					// close_sound
		TString<32> shapeName;					// shape_name ("DEFAULT_TEXTURE")
		int idsInfo;							// infocard_ids / ids_info
		bool animatedTextures;					// animated_textures
	};

	// A projectile (CliMunition below; mines and counter measures get a
	// plain one).
	struct CliProj : public CliRoot
	{
		CliProj();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		float constEffectDelay;					// const_effect_delay
		ID_String constEffect;					// const_effect
		ID_String oneShotSound;					// one_shot_sound
	};

	struct CliMunition : public CliProj
	{
		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;
		void load(bool param) override;
		void unload() override;

		// One of the hit effects at random (null: none).
		EffectArch* GetHitEffect() const;

		// Finds and references the hit effects (as HitEffect::Load).
		void LoadHitEffects(bool param)
		{
			if (!hitEffects.empty())
			{
				UnloadHitEffects();
			}

			hitEffects.reserve(hitEffectIds.size());
			for (unsigned int id : hitEffectIds)
			{
				EffectArch* effect = EffectArch_Find(id);
				if (effect != nullptr)
				{
					effect->AddRef(param);
					hitEffects.push_back(effect);
				}
			}
		}

		void UnloadHitEffects()
		{
			for (EffectArch* effect : hitEffects)
			{
				effect->Release();
			}
			hitEffects.clear();
		}

		CacheString hpTrailParent;				// HP_trail_parent
		std::vector<unsigned int> hitEffectIds;	// munition_hit_effect (CreateID)
		std::vector<EffectArch*> hitEffects;	// the loaded ones (load)
	};

	struct CliAsteroid : public CliRoot
	{
		CliAsteroid();

		bool read(INI_Reader& ini) override;
		void copy(const ICliObj* other) override;
	};

	struct CliDynamicAsteroid : public CliRoot
	{
		CliDynamicAsteroid();

		bool read(INI_Reader& ini) override;
		void copy(const ICliObj* other) override;

		ID_String particleEffect;				// particle_effect
		bool hasParticleEffect;
	};

	struct CliEQEngine : public CliRoot
	{
		CliEQEngine();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		U32 insideSoundCone;					// inside_sound_cone
		U32 outsideSoundCone;					// outside_sound_cone (360)
		float outsideConeAttenuation;			// outside_cone_attenuation
		ID_String rumbleSound;					// rumble_sound
		int rumblePitchMin;						// rumble_pitch_range
		int rumblePitchMax;
		int rumbleAttenMin;						// rumble_atten_range
		int rumbleAttenMax;
		ID_String characterStartSound;			// character_start_sound
		ID_String characterLoopSound;			// character_loop_sound
		int characterPitchMin;					// character_pitch_range
		int characterPitchMax;
		ID_String engineKillSound;				// engine_kill_sound
		ID_String cruiseStartSound;				// cruise_start_sound
		ID_String cruiseLoopSound;				// cruise_loop_sound
		ID_String cruiseStopSound;				// cruise_stop_sound
		ID_String cruiseDisruptSound;			// cruise_disrupt_sound
		ID_String cruiseBackfireSound;			// cruise_backfire_sound
		ID_String flameEffect;					// flame_effect
		ID_String trailEffect;					// trail_effect
		ID_String trailEffectPlayer;			// trail_effect_player
		ID_String cruiseDisruptEffect;			// cruise_disrupt_effect
	};

	struct CliEQShieldGenerator : public CliRoot
	{
		CliEQShieldGenerator();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;
		void load_hit_effects(bool param) override;
		void unload_hit_effects() override;

		// An effect for a hit on the shield (as CliRoot::GetHitEffect).
		EffectArch* GetHitEffect(float hit) const;

		ID_String shieldCollapseParticle;		// shield_collapse_particle
		ID_String shieldCollapseSound;			// shield_collapse_sound
		ID_String shieldRebuiltSound;			// shield_rebuilt_sound
		std::vector<HitEffect> shieldHitEffects;	// shield_hit_effects
	};

	struct CliEQThruster : public CliRoot
	{
		CliEQThruster();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		ID_String particles;					// particles
		CacheString hpParticles;				// hp_particles
	};

	// Guns, mine and counter measure droppers.
	struct CliEQLauncher : public CliRoot
	{
		CliEQLauncher();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;
		void load(bool param) override;

		ID_String flashParticleName;			// flash_particle_name
		float flashRadius;						// flash_radius (4)
		TString<32> lightAnim;					// light_anim
		ID_String dryFireSound;					// dry_fire_sound
	};

	struct CliEQGun : public CliEQLauncher
	{
		bool read(INI_Reader& ini) override;
		void copy(const ICliObj* other) override;

		ID_String turretSound;					// turret_sound
	};

	struct CliEQLight : public CliRoot
	{
		CliEQLight();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		Vector color;							// color (/ 255; also the glow colour if that is 0)
		Vector glowColor;						// glow_color
		Vector minColor;						// min_color
		float bulbSize;							// bulb_size (1)
		float glowSize;							// glow_size (1)
		float avgDelay;							// avg_delay
		float blinkDuration;					// blink_duration (0.3)
		float intensity;						// intensity
		float flareConeMin;						// flare_cone: cos(second value) (-1)
		float flareConeMax;						// cos(first value) (-1)
		float lightsourceCone;					// lightsource_cone (180)
	};

	struct CliEQTractor : public CliRoot
	{
		CliEQTractor();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		unsigned char color[3];					// color (r, g, b; 255 each)
		ID_String operatingEffect;				// operating_effect
		ID_String tractorCompleteSnd;			// tractor_complete_snd
	};

	struct CliEQAttachedFX : public CliRoot
	{
		CliEQAttachedFX();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		ID_String particles;					// particles
		bool useThrottle;						// use_throttle
	};

	struct CliEQInternalFX : public CliRoot
	{
		CliEQInternalFX();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		ID_String useSound;						// use_sound
		float insideSoundCone;					// inside_sound_cone (360)
		float outsideSoundCone;					// outside_sound_cone (360)
		float outsideConeAttenuation;			// outside_cone_attenuation
	};

	struct CliEQTradeLane : public CliRoot
	{
		CliEQTradeLane();

		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		// The five effects of a ring (the player's, else the ships'), found
		// and referenced with the first reference; the references after it.
		int load_effects();

		// Releases the effects with the last reference; the references left.
		int unload_effects();

		ID_String tlPlayerEnter;				// tl_player_enter
		ID_String tlPlayerTravel;				// tl_player_travel
		ID_String tlPlayerSplash;				// tl_player_splash
		ID_String tlPlayerExit;					// tl_player_exit
		ID_String tlPlayerDisrupt;				// tl_player_disrupt
		ID_String tlShipEnter;					// tl_ship_enter
		ID_String tlShipTravel;					// tl_ship_travel
		ID_String tlShipSplash;					// tl_ship_splash
		ID_String tlShipExit;					// tl_ship_exit
		ID_String tlShipDisrupt;				// tl_ship_disrupt
		ID_String tlRingActive;					// tl_ring_active
		ID_String tlRingShield;					// tl_ring_shield
		ID_String tlRingTube;					// tl_ring_tube
		ID_String tlRingActiveStart;			// tl_ring_active_start
		ID_String tlRingActiveLoop;				// tl_ring_active_loop
		ID_String tlRingActiveEnd;				// tl_ring_active_end
		float secsBeforeEnter;					// secs_before_enter (1)
		float secsBeforeExit;					// secs_before_exit (1)
		float secsBeforeSplash;					// secs_before_splash (1)
		float activationStart;					// activation_start (600)
		float activationEnd;					// activation_end (300)
		float spinAccel;						// spin_accel (25)
		float spinMax;							// spin_max (50)
		int effectRefs;							// load_effects / unload_effects (0)
		EffectArch* effects[5];					// enter, travel, splash, exit, disrupt (load_effects)
	};

	struct CliEQRepairDroid : public CliRoot
	{
		bool read(INI_Reader& ini) override;
		void redefine(const ICliObj* other) override;
		void copy(const ICliObj* other) override;

		ID_String activeEffect;					// active_effect
	};

	// Shields activate no materials.
	struct CliEQShield : public CliRoot
	{
		void activate() override
		{
		}
	};

	// The client's factory: the client object of an archetype class (a plain
	// CliRoot for the others), with a reference.
	struct CliFactory : public ICliObjFactory
	{
		long create(AClassType type, ICliObj** obj) override;
	};
}

// The factory the client hands to Common's archetype loader.
extern Archetype::CliFactory cliFactory;

#endif // LANCER_CMN_CLIARCH_H
