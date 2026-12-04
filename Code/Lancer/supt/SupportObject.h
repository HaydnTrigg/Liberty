#pragma once

#ifndef LANCER_SUPT_SUPPORTOBJECT_H
#define LANCER_SUPT_SUPPORTOBJECT_H

#include <windows.h>

#include <list>
#include <vector>

#include <EngBase/IEngine.h>

/*
 * supt/SupportObject.h
 *
 * The base of the objects of the bases' rooms and of the intro
 * (supt/SupportObject.cpp): the room itself (gf/RoomControl's RoomObject),
 * props, characters, the player's ship and the dealer's ships. Every one is in
 * a list of all of them from its construction to its destruction; Support's
 * frame updates them, the room draws its own ones by their sort groups and
 * lights them by these flags. The material libraries loaded for an object are
 * released with it.
 */

class RoomObject;
struct ICamera;
struct MaterialLibEntry;
struct Thorn_Scene;

namespace Archetype
{
	struct CliRoot;
}

class SupportObject
{
public:
	// 'room': the room the object belongs to (nullptr for the room itself).
	explicit SupportObject(RoomObject* room);
	virtual ~SupportObject();

	// Never overridden nor called.
	virtual bool unknown04()
	{
		return false;
	}

	// Whether the room's ambient colour lights the object (else none does).
	virtual bool is_ambient_lit()
	{
		return ambient_lit;
	}

	// The height of the floor the object stands on.
	virtual void set_floor_height(float height)
	{
		floor_height = height;
	}

	virtual float get_floor_height()
	{
		return floor_height;
	}

	// The frame's update (Support's frame, unless skip_update).
	virtual void update(double dt) = 0;

	// The object's engine instance (-1: none).
	virtual INSTANCE_INDEX get_instance()
	{
		return -1;
	}

	// The room's three passes over its objects: the objects, then their
	// lights (the light bulbs of their equipment), then their effects.
	virtual void draw(ICamera* camera)
	{
	}

	virtual void draw_lights(ICamera* camera)
	{
	}

	virtual void draw_effects(ICamera* camera)
	{
	}

	// The object's hotspots (supt/Hotspot): the mouse entered one, left it,
	// clicked it.
	virtual void on_hotspot_enter(int id, const POINT* point)
	{
	}

	virtual void on_hotspot_leave(int id, const POINT* point)
	{
	}

	virtual void on_hotspot_click(int id, const POINT* point)
	{
	}

	// Empties the list (supt/Support, at the shutdown).
	static void clear_all();

	static std::list<SupportObject*>* all();

	// The client archetype's LODs applied to the instance (unless -1).
	static void apply_lods(Archetype::CliRoot* root, INSTANCE_INDEX instance);

	// The ambient colour of the scene the object's script set (three ints,
	// 0 - 255); nullptr without a scene: the room's.
	const int* get_ambient_color() const;

	void set_ambient_lit(bool value)
	{
		ambient_lit = value;
	}

	void set_lit(bool value)
	{
		lit = value;
	}

	void set_fog(bool value)
	{
		fog = value;
	}

	void set_render_type(unsigned int type)
	{
		render_type = type;
	}

	void set_light_group(unsigned char group)
	{
		light_group = group;
	}

	void set_sort_group(signed char group)
	{
		sort_group = group;
	}

	void set_envmap(bool value)
	{
		envmap = value;
	}

	void set_running_lights(bool value)
	{
		running_lights = value;
	}

	unsigned int get_render_type() const
	{
		return render_type;
	}

	signed char get_sort_group() const
	{
		return sort_group;
	}

	bool skip_update = false;				// Support's frame does not update it (a character its scripts drive)
	RoomObject* room;						// the room it belongs to
	Thorn_Scene* scene = nullptr;			// the scene of the script that drives it (Thorn_Compound / Thorn_Deformable set it)
	bool ambient_lit = true;				// the set script's entity flag 2
	bool lit = true;						// lit by the room's lights (entity flag 4)
	bool fog = true;						// the room's fog applies (not "nofog")
	bool envmap = false;					// its archetype has an environment map material
	bool running_lights = false;			// its equipment's light bulbs are shown
	unsigned char light_group = 0;			// the lights of this group light it ("lt_grp")
	signed char sort_group = 0;				// the room draws the groups in order ("srt_grp")
	unsigned int render_type = 0;			// ThornGetRenderType: 0 the renderer, 1 / 2 the appearance's passes
	float floor_height = 0.0f;
	std::vector<MaterialLibEntry*> materials;	// released with the object (MaterialLib_Release)
};

#endif // LANCER_SUPT_SUPPORTOBJECT_H
