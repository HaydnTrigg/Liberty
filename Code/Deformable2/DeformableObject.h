#pragma once

#ifndef DEFORMABLEOBJECT_H
#define DEFORMABLEOBJECT_H

#include <math.h>

#include "Deformable2.h"
#include "IDeformable.h"
#include "DeformablePart.h"

#include <Core/llist.h>		// LList

/*
 * DeformableObject.h
 *
 * DeformableObject is what a deformable handle (IDeformable) points at: the
 * parts, the scripts that are running on the skeleton and the IK aims.
 *
 * Descends from Conquest's defcomp (deform.h). The deformables of this
 * library stand on the x-z plane and look along k.
 */

struct IKScriptLink;

// Something that drives the skeleton: an animation script or an IK aim. The
// address of the link of an aim is its handle.
struct ScriptLink
{
	bool			ik_script;
	union
	{
		SCRIPT_INST		instance;
		IKScriptLink*	ik;
	};
	float			start_height;

	ScriptLink*		prev;
	ScriptLink*		next;

	ScriptLink(void)
	{
		ik_script = false;
		instance = INVALID_SCRIPT_INST;
		start_height = 0;
	}

	// Lets go of the script instance or of the aim.
	void release(IAnimation2* anim);
};

struct DeformableObject final : public Animation::IEventHandler
{
// Data members.
	int							num_parts;
	DeformablePart*				parts;

	LList<ScriptLink>			active_scripts;

	Animation::IEventHandler*	callback;
	void*						user_data;

	float						floor_height;
	float						last_height;		// of the root above the floor, when no script was running
	float						deform_timer;		// time left until the vertices are skinned again

// Methods.
	DeformableObject(void);
	~DeformableObject(void);

	// Lets go of the scripts and aims that have run out.
	void update(void);

	Quaternion get_heading_quaternion(const Matrix& R) const
	{
		Vector heading = R.get_k();
		float angle = atan2(heading.x, heading.z);
		Vector u(0, 1, 0);
		return Quaternion(u, angle);
	}

	// The copy of pos with the "up" component replaced.
	Vector adjust_height(const Vector& pos, float height) const
	{
		return Vector(pos.x, height, pos.z);
	}

//
// USER API. All functions above are for internal use.
//

	// Returns false when a part has no skeleton; the object is good for
	// nothing but its destruction then.
	bool create(DeformDesc& desc, Animation::IEventHandler* callback = NULL, void* user_data = NULL, IEngineInstance* user_instance = NULL);
	void destroy(void);

	SCRIPT_INST start_motion(
						SCRIPT_SET_ARCH set,
						const char* script_name,

					// start_time: Animation::BEGIN, Animation::CUR, Animation::END, or positive number
					// indicating time from beginning of motion.
						float start_time,

					// transition_duration: length of transition from previous motion/pose to new motion.
						float transition_duration,

					// time_scale: scalar applied to time passage for this motion.
						float time_scale = 1.0f,

					// weight: scalar applied to motion's effect on objects/joints.
						float weight = 1.0f,

					// flags: can be any valid combination of Animation flags. See AnimTypes.h.
						unsigned int flags = Animation::FORWARD,

					// heading: start heading for motion. MUST BE POSITIVE, 0 <= heading <= 2PI.
					// negative number means use current heading.
						float heading = -1.0f,

					//per motion user data that will overide this->user_data
						void* user_data = NULL);

	SCRIPT_INST start_motion_locked(	SCRIPT_SET_ARCH set, const char* script_name,
										float start_time,
										float transition_duration,
										float time_scale,
										float weight,
										unsigned int flags,
										float heading,
										INSTANCE_INDEX locked_bone);

	void stop_motion(void);
	void stop_single_motion(const SCRIPT_INST);

	HANDLE	start_aim(const AimDesc& desc, float transition_duration);
	void	end_aim(HANDLE aim);

// You MUST call deform() to compute the current deformed vertex positions before rendering.
	void deform(const int* mesh_index, float dt);
	void render(const int* mesh_index, struct ICamera* camera, vis_state& vis, struct IMaterial* material, U32 flags);

	// The engine instance of the root bone of the first part.
	INSTANCE_INDEX get_root(void) const
	{
		if (parts == NULL || parts[0].skeleton == NULL)
		{
			return INVALID_INSTANCE_INDEX;
		}

		return parts[0].skeleton->get_root();
	}

	void set_position(const Vector& p);
	void set_orientation(const Matrix& R);

	void set_floor_height(float height);

	U32 get_num_active_scripts(void);
	void describe_active_scripts(ActiveScriptDesc* desc);

	bool enumerate_hardpoints(DEFORM_HARDPOINT_CALLBACK callback, void* context);
	bool get_statistics(DeformableStatistics* stats) const;
	bool get_bounding_sphere(float* radius, Vector* center) const;

	// *** Animation::IEventHandler methods ***

	DEFMETHOD_(void, on_event)(CHANNEL_INSTANCE_INDEX channel_id, void* user_supplied, const EventIterator& event_iterator) override;
	DEFMETHOD_(void, on_finished)(CHANNEL_INSTANCE_INDEX channel_id, void* user_supplied) override;
	DEFMETHOD_(void, on_loop)(CHANNEL_INSTANCE_INDEX channel_id, Transform& T, void* user_supplied) override;

private:

	// The transform of the root bone of the first part.
	const Transform& root_transform(void) const
	{
		return parts[0].skeleton->bones[0].transform;
	}

	// The script the channel belongs to, NULL if there is none.
	ScriptLink* find_script(CHANNEL_INSTANCE_INDEX channel_id) const;

	// The link of an aim that is still in the list, NULL for any other handle.
	ScriptLink* find_aim(HANDLE aim) const;
};

#endif // DEFORMABLEOBJECT_H
