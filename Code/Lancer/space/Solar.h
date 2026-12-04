#pragma once

#ifndef LANCER_SPACE_SOLAR_H
#define LANCER_SPACE_SOLAR_H

#include <Common/ID_String.h>
#include <Common/TString.h>
#include <x86math/3dMath.h>

#include "space/ClientHandlers.h"

/*
 * space/Solar.h
 *
 * The client's solars (space/Solar.cpp; ObjDB's kind 2, their Common.dll
 * objects CSolars): Solar_Create makes one from an [Object] section of the
 * system file - the CSolar from the section, then the solar's own keys (ring,
 * burn_color, dock_script, voice, jump_effect, star). A solar with a star
 * draws and sizes itself through the star (space/StarEffects.h), a waypoint
 * draws as a marker scaled with the player's distance, a jump gate or hole
 * keeps its JumpGateEffect (space/JumpGateEffect.h) while it is open, and a
 * docking solar plays its open and close sounds.
 */

class INI_Reader;
struct JumpGateEffect;

namespace StarEffects
{
	class Star;
}

struct Solar : public EquippedObj
{
	Solar();
	virtual ~Solar();

	// GameObject
	void make_cobject(Archetype::Root* arch) override;
	bool find_cobject(const unsigned int& id) override;
	void on_created() override;
	void update(float dt) override;
	float get_radius(Vector& center) override;
	ObjectLod draw(ICamera* camera, ObjectLod lod, const Transform* modifier, IMaterial* appearance) override;
	void hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
		unsigned short other_sub_obj) override;
	void hit_by_munition(const CollisionInfo& info, unsigned short sub_obj, GameObject* munition) override;
	void explode(const Vector* position) override;

	// INotify
	void notify(INotify::Event event, void* data) override;

	// (ACTIVATEOBJECT) a trade lane ring's state; the CSolar activated
	// (multiplayer).
	void activate_object(bool activate, unsigned int param);

	// The solar's own keys of its [Object] section.
	void load(INI_Reader& ini);

	// A jump gate's or hole's effect (made while it is open).
	JumpGateEffect* get_jump_gate_effect();

	StarEffects::Star* star;			// its star ("star": an archetype with one)
	TString<260> dockScript;			// dock_script
	bool ringActive;					// a trade lane ring's state (event 17)
	Vector burnColor;					// burn_color (0 - 1; white)
	ID_String jumpEffect;				// jump_effect
	JumpGateEffect* jumpGateEffect;		// a jump gate's or hole's effect while it is open
};

// A solar of an [Object] section of the system file; false if the section has
// no solar archetype.
bool Solar_Create(INI_Reader& ini);

// The solars' share of the level of detail (0.5 - 2): the planets' sphere
// meshes.
void Solar_SetLodScale(float scale);

#endif // LANCER_SPACE_SOLAR_H
