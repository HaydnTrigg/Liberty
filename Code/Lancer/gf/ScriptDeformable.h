#pragma once

#ifndef LANCER_GF_SCRIPTDEFORMABLE_H
#define LANCER_GF_SCRIPTDEFORMABLE_H

#include <windows.h>

#include <Common/Csys.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "gf/CharacterObject.h"
#include "gf/ThornComponent.h"

/*
 * gf/ScriptDeformable.h
 *
 * The deformable entities of a script, its actors (gf/ScriptDeformable.cpp):
 * a character of the room (gf/CharacterObject.h) that the script's motions
 * and IK aims play on (Deformable2's IDeformable), up to 32 of each at a
 * time. The actor is the speaker of the script's voice lines of its name.
 */

inline constexpr int MAX_DEFORM_MOTIONS = 32;
inline constexpr int MAX_DEFORM_AIMS = 32;

// A motion of the character.
struct DeformMotion
{
	DeformMotion();

	SCRIPT_INST			inst;
	unsigned int		id;				// the script's name's
	S32					event_id;		// the event that started it
	bool				active;
};

// An IK aim of the character.
struct DeformAim
{
	DeformAim();

	HANDLE				handle;
	U32					ik_id;			// the event's
	Csys				target;			// in the character's frame
	bool				active;
	bool				started;
};

struct Thorn_Deformable : Thorn_Component
{
	Thorn_Deformable(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	// The character's frame.
	Csys get_frame();

	HANDLE get_deformable();

	// A free aim slot set to the event's target (-1: none).
	int alloc_aim(U32 ik_id, Vector pos, Matrix orient)
	{
		int slot = -1;
		for (int i = 0; i < MAX_DEFORM_AIMS; i++)
		{
			if (!aims[i].active)
			{
				slot = i;
				break;
			}
		}
		if (slot != -1)
		{
			aims[slot].ik_id = ik_id;
			aims[slot].target.pos = pos;
			aims[slot].active = true;
			aims[slot].target.orient = orient;
		}
		return slot;
	}

	// The motions and aims stopped.
	void stop() override;

	// The voice and the character if the speaker's name is the entity's.
	bool get_speaker(const char* name, U32* voice, CharacterObject** character) override;

	// The character's root instance.
	INSTANCE_INDEX get_instance() override
	{
		return character->get_instance();
	}

	// The scene to the character.
	void set_scene(Thorn_Scene* scene) override;

	void set_lighting(bool lit_ambient, bool lit_dynamic, bool fog, bool running_lights) override;

	// ICompoundControl
	DEFMETHOD(start_motion)(const ThornMotionEvent& event) override;
	DEFMETHOD(stop_motion)(const ThornMotionEvent& event) override;
	DEFMETHOD(set_floor_height)(SINGLE height) override;
	DEFMETHOD(update)(U32 deltaTime) override;
	DEFMETHOD(connect_hardpoints)(const ThornConnectHardpointsEvent& event) override;
	DEFMETHOD(disconnect_hardpoints)(const ThornConnectHardpointsEvent& event) override;
	DEFMETHOD(get_part_transform)(U32 target_type, const char* target_part, Transform& transform) override;
	DEFMETHOD(get_floor_height)(SINGLE& height) override;
	DEFMETHOD(set_transform)(const Transform& transform) override;
	DEFMETHOD(get_transform)(Transform& transform) override;

	// IIKControl
	DEFMETHOD(start_ik)(const ThornIKEvent& event, const Vector& ik_pos, const Matrix& ik_orient) override;
	DEFMETHOD(stop_ik)(const ThornIKEvent& event) override;
	DEFMETHOD(update_ik)(const ThornIKEvent& event, const Vector& ik_pos, const Matrix& ik_orient) override;

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override;
	DEFMETHOD(set_orientation)(const Matrix& orientation) override;
	DEFMETHOD(get_position)(Vector& position) override;
	DEFMETHOD(get_orientation)(Matrix& orientation) override;

	CharacterObject*	character;
	char*				name;							// the speaker's (malloc_strcpy)
	float				floor_height;
	DeformMotion		motions[MAX_DEFORM_MOTIONS];
	DeformAim			aims[MAX_DEFORM_AIMS];
};

#endif // LANCER_GF_SCRIPTDEFORMABLE_H
