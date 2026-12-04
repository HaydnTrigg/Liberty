#pragma once

#ifndef IFLAPPEARANCE_H
#define IFLAPPEARANCE_H

#include <DACOM.h>
#include <EngBase/IEngine.h>

/*
 * IFLAppearance.h
 *
 * The engine's appearance interface ("IFLAppearance", the "FLAppearance"
 * component of flmaterials.dll, which the engine aggregates; the game asks
 * DALib::Engine for it): how an instance is drawn - a value of its look (an
 * environment map's name, a cloak's opacity), the override materials that
 * draw a model with another look, the backdrop and star sphere of the rooms
 * and the shadows under the objects of a room.
 *
 * The methods are in the order of the shipped vtable.
 */

class Vector;
struct ICamera;
struct IMaterial;

#define IID_IFLAppearance DACOM_MAKE_IID("IFLAppearance")

// The override materials get_material hands out, by their index.
enum AppearanceMaterial
{
	APPEARANCE_COLORIZE,		// ColorizeMaterial
	APPEARANCE_WIRE,			// WireMaterial
	APPEARANCE_WIRE2,			// WireMaterial2
	APPEARANCE_CLOAK,			// CloakMaterial
	APPEARANCE_ENVMAP,			// EnvMapMaterial
	APPEARANCE_BACKDROP,		// BackdropMaterial
	APPEARANCE_STARSPHERE,		// StarsphereMaterial
	APPEARANCE_SHADOW,			// ShadowMaterial
	APPEARANCE_VISIBLE_COUNTER,	// VisibleCounterMaterial
	APPEARANCE_MATERIAL_COUNT
};

// An instance that gets a shadow and the height of the floor it falls on.
struct AppearanceInstance
{
	INSTANCE_INDEX instance;
	float floor_height;
};

// The colour an instance drawn with HUDIconMaterial or ExclusionZoneMaterial
// takes from its engine user data (a pointer to one of these): the ambient
// colour (ExclusionZoneMaterial does not read its alpha) and the opacity.
struct AppearanceColor
{
	float r;
	float g;
	float b;
	float a;
	float opacity;
};

struct DACOM_NO_VTABLE IFLAppearance : public IDAComponent
{
	// A pointer-sized value of the instance's look: the name of its
	// environment map (a pointer to the string, e.g. the rooms'
	// "envmapbasic"), its cloak's opacity or a nomad's fade (the bits of a
	// float in the low 32 bits). The override materials read it from the
	// instance's root.
	DEFMETHOD(set_value) (INSTANCE_INDEX instance, uintptr_t value) = 0;

	// The value set_value gave the instance (GR_GENERIC: none).
	DEFMETHOD(get_value) (INSTANCE_INDEX instance, uintptr_t* value) = 0;

	// The instance's own look back: its value is forgotten.
	DEFMETHOD(restore) (INSTANCE_INDEX instance) = 0;

	// The room's glare: the direction of its light and its colour. Switches
	// the glare on. Nothing reads either.
	DEFMETHOD(set_glare_direction) (const Vector& direction, const Vector& color) = 0;

	// The glare on or off. Nothing reads it.
	DEFMETHOD(set_glare) (bool enable) = 0;

	// An override material (AppearanceMaterial; GR_GENERIC when it could not
	// be made). No reference is added.
	DEFMETHOD(get_material) (int type, IMaterial** material) = 0;

	// The instance drawn with the backdrop material: its own materials
	// without the depth buffer, with the near and far planes at 1 and 200000
	// (the rooms' render type 2).
	DEFMETHOD(render_backdrop) (ICamera* camera, INSTANCE_INDEX instance) = 0;

	// The instance drawn with the star sphere material, seen from the
	// camera's orientation at the origin with a white ambient light (the
	// rooms' render type 1, the star sphere's models).
	DEFMETHOD(render_starsphere) (ICamera* camera, INSTANCE_INDEX instance) = 0;

	// The shadows ("efxshadow") under a list of objects (ships, props): the
	// size of each archetype's bounding box, growing and fading with the
	// object's height above the floor. unused is not read.
	DEFMETHOD(render_object_shadows) (ICamera* camera, const AppearanceInstance* instances, int count, int unused) = 0;

	// The shadows under a list of characters: a small shadow of a fixed
	// opacity on the floor raised by 0.05, scaled as the last object shadow
	// was. unused is not read.
	DEFMETHOD(render_character_shadows) (ICamera* camera, const AppearanceInstance* instances, int count, int unused) = 0;

	// What drawing the instance would draw, without drawing it (the visible
	// counter material): counts[0] the draw calls, counts[1] the indices,
	// counts[2] the vertices.
	DEFMETHOD(count_visible) (ICamera* camera, INSTANCE_INDEX instance, U32* counts) = 0;
};

#endif // IFLAPPEARANCE_H
