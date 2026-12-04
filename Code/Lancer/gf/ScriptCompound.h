#pragma once

#ifndef LANCER_GF_SCRIPTCOMPOUND_H
#define LANCER_GF_SCRIPTCOMPOUND_H

#include <Common/Csys.h>
#include <Common/HardpointSummary.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>

#include "gf/ThornComponent.h"

/*
 * gf/ScriptCompound.h
 *
 * The compound entities of a script (gf/ScriptCompound.cpp): an engine
 * instance of a model - a prop of the room, the player's ship or a prop made
 * for the script (gf/Script.cpp's load_compound) - with its animation
 * scripts, up to 16 motions at a time by the id of the event that started
 * them, in a frame of the script's scene. The instance's transform is the
 * frame composed with the model's origin.
 */

class SupportObject;

inline constexpr int MAX_COMPOUND_MOTIONS = 16;

struct Thorn_Compound : Thorn_Component
{
	Thorn_Compound(const Csys& csys, const Csys& origin, ThornScript* script, const ThornEntity& entity);

	// The instance and its hardpoints.
	void set_instance(INSTANCE_INDEX instance);

	void reset_motions();

	// The first free motion, for the event of that id; -1 when all are used.
	int add_motion(S32 event_id)
	{
		for (int i = 0; i < MAX_COMPOUND_MOTIONS; i++)
		{
			if (!motion_used[i])
			{
				motion_event[i] = event_id;
				motion_used[i] = true;
				return i;
			}
		}
		return -1;
	}

	// The transform of the engine instance.
	GENRESULT get_root_transform(Transform& transform)
	{
		if (instance == -1)
		{
			return GR_GENERIC;
		}
		const Vector pos = DALib::Engine->get_position(instance);
		const Matrix orient = DALib::Engine->get_orientation(instance);
		transform.translation = pos;
		static_cast<Matrix&>(transform) = orient;
		return GR_OK;
	}

	// The motion stopped and released.
	void remove_motion(int slot)
	{
		DALib::Anim->script_stop(motion[slot]);
		DALib::Anim->release_script_inst(motion[slot]);
		motion[slot] = -1;
		motion_event[slot] = -1;
		motion_used[slot] = false;
	}

	// The motions stopped.
	void stop() override;

	INSTANCE_INDEX get_instance() override
	{
		return instance;
	}

	// The scene to the object made for the script.
	void set_scene(Thorn_Scene* scene) override;

	void set_lighting(bool lit_ambient, bool lit_dynamic, bool fog, bool running_lights) override;

	// ICompoundControl
	DEFMETHOD(start_motion)(const ThornMotionEvent& event) override;
	DEFMETHOD(stop_motion)(const ThornMotionEvent& event) override;
	DEFMETHOD(set_transform)(const Transform& transform) override;
	DEFMETHOD(get_transform)(Transform& transform) override;
	DEFMETHOD(get_part_transform)(U32 target_type, const char* target_part, Transform& transform) override;
	DEFMETHOD(connect_hardpoints)(const ThornConnectHardpointsEvent& event) override;
	DEFMETHOD(disconnect_hardpoints)(const ThornConnectHardpointsEvent& event) override;

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override;
	DEFMETHOD(set_orientation)(const Matrix& orientation) override;
	DEFMETHOD(get_position)(Vector& position) override;
	DEFMETHOD(get_orientation)(Matrix& orientation) override;

	SupportObject*		object;									// a prop, or the player's ship
	INSTANCE_INDEX		instance;
	SCRIPT_SET_ARCH		scripts;								// the model's animation scripts
	S32					category;								// PetalInterfaceDatabase's (6: a prop of the room)
	bool				owned;									// the object was made for the script
	Csys				origin;									// the model's origin in the frame
	Csys				frame;									// in the script's scene
	SCRIPT_INST			motion[MAX_COMPOUND_MOTIONS];
	S32					motion_event[MAX_COMPOUND_MOTIONS];		// the id of the event that started it
	bool				motion_used[MAX_COMPOUND_MOTIONS];
	HardpointSummary	hardpoints;
};

#endif // LANCER_GF_SCRIPTCOMPOUND_H
