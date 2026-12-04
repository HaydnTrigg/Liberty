#include <DACOM.h>

#include "Thorn.h"
#include "ThornEvents.h"
#include "ParamCurve.h"
#include "ThornUtil.h"

#include <string>
#include <type_traits>

/*
 * ThornEvents.cpp
 *
 * The event classes (one per ThornEventType) the script engine instantiates
 * from the data of a script.
 *
 * What differs from the shipped DLL:
 *   - An event looks at what kind of entity it has been given. The shipped
 *     events take the entity for the kind they expect (a motion for a
 *     compound, a sound event for a sound ...) and use whatever is in its
 *     place in an entity of another kind as a control interface.
 *   - Every event gives its parameter curve back when it goes. The shipped
 *     events that do not use the curve never do.
 *   - The orientation of an IK target and of a look-at starts out as the
 *     identity where the shipped code leaves it uninitialized (it only shows
 *     with an axis that is none).
 */

//--------------------------------------------------------------------------//
// ScriptEvent
//--------------------------------------------------------------------------//

// Every event object there has ever been in the process has a number of its own.
static S32 event_count = 0;

ScriptEvent::ScriptEvent(void)
{
	time = 0;
	id = event_count++;
	type = K_EVENT_UNDEFINED;
	entity1 = K_ENTITY_INVALID_INDEX;
	entity2 = K_ENTITY_INVALID_INDEX;
	end_time = 0;
	scene = NULL;
	scene_up = NULL;
	scene_front = NULL;
}

void ScriptEvent::set_end_time(void)
{
	const ThornEvent* data = get_data();

	if (data->thorn_flags & THORN_USE_SCRIPT_DURATION)
	{
		end_time = -1;
	}
	else
	{
		end_time = data->duration + data->event_time;
	}
}

bool ScriptEvent::is_running(U32 now) const
{
	return now < (U32)end_time || end_time < 0;
}

SINGLE ScriptEvent::get_percent(U32 now, bool use_period)
{
	const ThornEvent* data = get_data();
	const S32 total = data->duration;

	if (total)
	{
		const U32 elapsed = now - data->event_time;

		if (data->param_curve)
		{
			if (use_period && data->pcurve_period > 0)
			{
				return data->param_curve->evaluate_step(elapsed, data->pcurve_period);
			}

			return data->param_curve->evaluate((SINGLE)elapsed / total);
		}

		return (SINGLE)elapsed / total;
	}

	return 1.0f;
}

bool ScriptEvent::get_part_transform(ScriptEntity* entity, U32 target_type, const char* target_part, Transform& transform) const
{
	if (target_part == NULL || target_type == K_TARGET_ROOT)
	{
		return false;
	}

	const ThornEntityType entity_type = entity->get_type();

	if (entity_type != K_ENTITY_DEFORMABLE && entity_type != K_ENTITY_COMPOUND)
	{
		return false;
	}

	CompoundEntity* compound = dynamic_cast<CompoundEntity*>(entity);

	if (compound == NULL || !compound->compound_control)
	{
		return false;
	}

	compound->compound_control->get_part_transform(target_type, target_part, transform);

	if (scene)
	{
		transform = scene->get_inverse() * transform;
	}

	return true;
}

//--------------------------------------------------------------------------//
// Helpers
//--------------------------------------------------------------------------//

// The entity of an id, if there is one and it is of the class asked for.
template <class Entity>
static Entity* find_entity(ScriptEntityMap& entities, S32 id)
{
	const auto it = entities.find(id);

	return it != entities.end() ? dynamic_cast<Entity*>(it->second) : NULL;
}

// The same, for one entity type of the class.
template <class Entity>
static Entity* find_entity(ScriptEntityMap& entities, S32 id, ThornEntityType type)
{
	Entity* entity = find_entity<Entity>(entities, id);

	return (entity && entity->get_type() == type) ? entity : NULL;
}

// Property animations go from the value a property has when the event starts
// to the target value of the event (or, if the event has a second entity, to
// the value that entity has at the time).
//
// The numbers are worked out in double precision, as the shipped code did on
// the floating point unit: an animation then arrives at exactly its target.
template <class T>
static T interpolate(T start, T target, SINGLE percent)
{
	if constexpr (std::is_integral_v<T>)
	{
		// As shipped: an unsigned property that goes down wraps around on
		// the way and only arrives where it should.
		return (T)(S64)((DOUBLE)(T)(target - start) * percent + (DOUBLE)start);
	}
	else
	{
		return (T)(((DOUBLE)target - start) * percent + start);
	}
}

static Vector interpolate(const Vector& start, const Vector& target, SINGLE percent)
{
	return Vector(interpolate(start.x, target.x, percent), interpolate(start.y, target.y, percent), interpolate(start.z, target.z, percent));
}

// What part of the way that is still left an animation covers in this step.
// (The animations that can follow a moving target go on from where the
// entity is now, not from where it was when the event started.)
static SINGLE get_step(SINGLE percent, SINGLE& last_percent)
{
	const DOUBLE delta = (DOUBLE)percent - last_percent;

	if (delta == 0.0)
	{
		return 0.0f;
	}

	if (percent < 1.0f)
	{
		const DOUBLE remaining = 1.0 - last_percent;

		last_percent = percent;

		return (remaining == 0.0) ? 1.0f : (SINGLE)(delta / remaining);
	}

	return 1.0f;
}

// Clears what all event types have.
static void init_event(ThornEvent& event)
{
	event.event_type = K_EVENT_UNDEFINED;
	event.event_time = 0;
	event.thorn_flags = 0;
	event.event_flags = 0;
	event.user_info = 0;
	event.event_id = K_EVENT_INVALID_INDEX;
	event.duration = 0;
	event.entity_index1 = K_ENTITY_INVALID_INDEX;
	event.entity_index2 = K_ENTITY_INVALID_INDEX;
	event.param_curve = NULL;
	event.pcurve_period = -1;
}

// Takes over what all event types have; the parameter curve is counted.
static void copy_event(ThornEvent& dst, const ThornEvent& src)
{
	IParamCurve* curve = src.param_curve;

	if (curve)
	{
		curve->AddRef();
	}

	if (dst.param_curve)
	{
		dst.param_curve->Release();
	}

	dst.event_type = src.event_type;
	dst.event_time = src.event_time;
	dst.thorn_flags = src.thorn_flags;
	dst.event_flags = src.event_flags;
	dst.user_info = src.user_info;
	dst.event_id = src.event_id;
	dst.duration = src.duration;
	dst.entity_index1 = src.entity_index1;
	dst.entity_index2 = src.entity_index2;
	dst.param_curve = curve;
	dst.pcurve_period = src.pcurve_period;
}

//
// An event class: the common part and the struct of ThornInterface.h for one
// event type.
//
template <class Data, ThornEventType Type>
class TypedEvent : public ScriptEvent, public Data
{
public:

	TypedEvent(void) : Data()
	{
		init_event(*this);
	}

	~TypedEvent(void) override
	{
		if (this->param_curve)
		{
			this->param_curve->Release();
		}
	}

	void set_data(const ThornEvent& event) override
	{
		copy_event(*this, event);

		this->event_type = Type;

		if (event.event_type == Type)
		{
			set_properties(static_cast<const Data&>(event));
		}
		else
		{
			clear_properties();
		}

		time = this->event_time;
		type = this->event_type;
		end_time = this->event_time + this->duration;
		entity1 = this->entity_index1;
		entity2 = this->entity_index2;
	}

	ThornEvent* get_data(void) override
	{
		return this;
	}

	bool stop(ScriptEntityMap& entities) override
	{
		unused(entities);

		return false;
	}

protected:

	// What set_data does with the part of the struct behind ThornEvent: takes
	// it from an event of the own type, or gives it its defaults.
	virtual void set_properties(const Data& data) = 0;
	virtual void clear_properties(void) = 0;
};

//--------------------------------------------------------------------------//
// K_EVENT_START_MOTION
//--------------------------------------------------------------------------//

class MotionEvent : public TypedEvent<ThornMotionEvent, K_EVENT_START_MOTION>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		set_end_time();

		CompoundEntity* entity = find_entity<CompoundEntity>(entities, entity1);

		if (entity && entity->compound_control)
		{
			return entity->compound_control->start_motion(*this) == GR_OK;
		}

		return false;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		unused(entities);

		return is_running(now);
	}

	bool stop(ScriptEntityMap& entities) override
	{
		CompoundEntity* entity = find_entity<CompoundEntity>(entities, entity1);

		if (entity && entity->compound_control)
		{
			entity->compound_control->stop_motion(*this);
		}

		return false;
	}

protected:

	void set_properties(const ThornMotionEvent& motion) override
	{
		heading = motion.heading;
		overlay = motion.overlay;
		start_time = motion.start_time;
		time_scale = motion.time_scale;
		start_xform = motion.start_xform;
		transition_duration = motion.transition_duration;
		translation_scale = motion.translation_scale;
		weight = motion.weight;
		script_name = assign_string(animation, motion.script_name);
		locked_bone = assign_string(bone, motion.locked_bone);
	}

	void clear_properties(void) override
	{
		heading = -1.0f;
		overlay = false;
		start_time = 0.0f;
		time_scale = 1.0f;
		start_xform = NULL;
		transition_duration = 0.0f;
		translation_scale = 1.0f;
		weight = 1.0f;
		script_name = NULL;
		locked_bone = NULL;
	}

	std::string		animation;		// script_name points into this
	std::string		bone;			// locked_bone points into this
};

//--------------------------------------------------------------------------//
// K_EVENT_START_IK
//--------------------------------------------------------------------------//

// entity1 is the compound whose chain is moved, entity2 what its end effector
// goes for (or a part of it).
class IKEvent : public TypedEvent<ThornIKEvent, K_EVENT_START_IK>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		set_end_time();

		CompoundEntity* entity = find_entity<CompoundEntity>(entities, entity1);
		ScriptEntity* target = find_entity<ScriptEntity>(entities, entity2);

		if (entity && target && entity->ik_control)
		{
			Vector position;
			Matrix orientation;

			aim(entity, target, position, orientation);

			return entity->ik_control->start_ik(*this, position, orientation) == GR_OK;
		}

		return false;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		CompoundEntity* entity = find_entity<CompoundEntity>(entities, entity1);
		ScriptEntity* target = find_entity<ScriptEntity>(entities, entity2);

		if (entity && target && entity->ik_control)
		{
			Vector position;
			Matrix orientation;

			aim(entity, target, position, orientation);

			entity->ik_control->update_ik(*this, position, orientation);
		}

		return is_running(now);
	}

	bool stop(ScriptEntityMap& entities) override
	{
		CompoundEntity* entity = find_entity<CompoundEntity>(entities, entity1);
		ScriptEntity* target = find_entity<ScriptEntity>(entities, entity2);

		if (entity && target && entity->ik_control)
		{
			entity->ik_control->stop_ik(*this);
		}

		return false;
	}

protected:

	// Where the target is, and the orientation that points from the end
	// effector to it: both in the space of the application.
	void aim(CompoundEntity* entity, ScriptEntity* target_entity, Vector& position, Matrix& orientation)
	{
		if (entity->compound_control)
		{
			entity->compound_control->get_part_transform(K_TARGET_PART, end_effector, end_effector_xform);

			if (scene)
			{
				end_effector_xform = scene->get_inverse() * end_effector_xform;
			}
		}

		Transform target;

		target.set_position(target_entity->get_position());
		get_part_transform(target_entity, target_type, target_part, target);

		position = target.get_position();
		orientation.set_identity();
		compute_orientation(orientation, target.get_position() - end_effector_xform.get_position(), front, up, scene_front, scene_up);

		if (scene)
		{
			position = *scene * position;
			orientation = scene->get_orientation() * orientation;
		}
	}

	void set_properties(const ThornIKEvent& ik) override
	{
		ik_id = (U32)(size_t)static_cast<ScriptEvent*>(this);
		count_to_root = ik.count_to_root;
		up = ik.up;
		front = ik.front;
		damping_factor = ik.damping_factor;
		point_at = ik.point_at;
		move_to = ik.move_to;
		transition_duration = ik.transition_duration;
		end_effector = assign_string(effector, ik.end_effector);
		target_part = assign_string(part, ik.target_part);
		target_type = ik.target_type;
	}

	void clear_properties(void) override
	{
		ik_id = (U32)(size_t)static_cast<ScriptEvent*>(this);
		count_to_root = 0;
		up = kYAxis;
		front = kNZAxis;
		damping_factor = 1.0f;
		point_at = false;
		move_to = false;
		transition_duration = 1.0f;
		end_effector = NULL;
		target_part = NULL;
		target_type = K_TARGET_ROOT;
	}

	std::string		effector;		// end_effector points into this
	std::string		part;			// target_part points into this
};

//--------------------------------------------------------------------------//
// K_EVENT_START_SOUND
//--------------------------------------------------------------------------//

class SoundEvent : public TypedEvent<ThornSoundEvent, K_EVENT_START_SOUND>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		set_end_time();

		SoundEntity* entity = find_entity<SoundEntity>(entities, entity1);

		if (entity && entity->sound_control)
		{
			return entity->sound_control->start_sound(*this, now) == GR_OK;
		}

		return false;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		unused(entities);

		return is_running(now);
	}

	bool stop(ScriptEntityMap& entities) override
	{
		SoundEntity* entity = find_entity<SoundEntity>(entities, entity1);

		if (entity && entity->sound_control)
		{
			entity->sound_control->stop_sound(*this);
		}

		return false;
	}

protected:

	void set_properties(const ThornSoundEvent& sound) override
	{
		start_time = sound.start_time;
	}

	void clear_properties(void) override
	{
		start_time = 0;
	}
};

//--------------------------------------------------------------------------//
// K_EVENT_USER_EVENT
//--------------------------------------------------------------------------//

// (any kind of entity can have a user event)
class UserEvent : public TypedEvent<ThornUserEvent, K_EVENT_USER_EVENT>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		set_end_time();

		ScriptEntity* entity = find_entity<ScriptEntity>(entities, entity1);

		if (entity && entity->user_event_control)
		{
			return entity->user_event_control->start_user_event(*this) == GR_OK;
		}

		return false;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		unused(entities);

		return is_running(now);
	}

	bool stop(ScriptEntityMap& entities) override
	{
		ScriptEntity* entity = find_entity<ScriptEntity>(entities, entity1);

		if (entity && entity->user_event_control)
		{
			entity->user_event_control->stop_user_event(*this);
		}

		return false;
	}

protected:

	void set_properties(const ThornUserEvent& user) override
	{
		unknown2C = user.unknown2C;
	}

	void clear_properties(void) override
	{
		unknown2C = 0;
	}
};

//--------------------------------------------------------------------------//
// K_EVENT_SET_CAMERA
//--------------------------------------------------------------------------//

// entity1 is the monitor, entity2 the camera it shows from now on.
class SetCameraEvent : public TypedEvent<ThornSetCameraEvent, K_EVENT_SET_CAMERA>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		CameraEntity* monitor = find_entity<CameraEntity>(entities, entity1);
		CameraEntity* camera = find_entity<CameraEntity>(entities, entity2);

		if (monitor && camera)
		{
			if (camera->add_link(monitor))
			{
				monitor->remove_links();
				monitor->add_link(camera);
			}

			if (camera->camera_control)
			{
				camera->camera_control->get_h_fov(camera->props.h_fov);
				camera->camera_control->get_v_to_h_aspect_ratio(camera->props.hvaspect);
				camera->camera_control->get_near_plane_distance(camera->props.near_plane);
				camera->camera_control->get_far_plane_distance(camera->props.far_plane);
			}

			monitor->set_properties(camera->props);
			monitor->set_position(camera->get_position());
			monitor->set_orientation(camera->get_orientation());
		}

		return false;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		unused(now);
		unused(entities);

		return false;
	}

protected:

	void set_properties(const ThornSetCameraEvent& set_camera) override
	{
		unused(set_camera);
	}

	void clear_properties(void) override
	{
	}
};

//--------------------------------------------------------------------------//
// K_EVENT_START_PATH_ANIMATION
//--------------------------------------------------------------------------//

// entity1 is what moves, entity2 the motion path it moves along.
class PathAnimEvent : public TypedEvent<ThornPathAnimEvent, K_EVENT_START_PATH_ANIMATION>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(entities);
		unused(now);

		set_end_time();

		length = stop_percent - start_percent;

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		ScriptEntity* entity = find_entity<ScriptEntity>(entities, entity1);
		MotionPathEntity* path = find_entity<MotionPathEntity>(entities, entity2);

		if (entity && path && path->motion_path)
		{
			const SINGLE percent = get_path_percent(now);

			Vector position = entity->get_position();
			Matrix orientation = entity->get_orientation();

			if (thorn_flags & THORN_UPDATE_POSITION)
			{
				Vector path_position(0, 0, 0);

				if (path->motion_path->get_position(percent, path_position) == GR_OK)
				{
					Transform path_xform;

					path_xform.set_orientation(path->get_orientation());
					path_xform.set_position(path->get_position());

					position = path_xform * (path_position + offset);
				}
			}

			if (thorn_flags & THORN_UPDATE_ORIENTATION)
			{
				if (thorn_flags & THORN_LOOK_AT_ENTITY)
				{
					Vector direction(0, 0, 0);

					if (path->motion_path->get_tangent(percent, direction) == GR_OK)
					{
						Transform path_xform;

						path_xform.set_orientation(path->get_orientation());
						direction = path_xform.rotate(direction);

						compute_orientation(orientation, direction, front, up, scene_front, scene_up);
					}
				}
				else
				{
					Quaternion path_orientation;

					if (path->motion_path->get_orientation(percent, path_orientation) == GR_OK)
					{
						orientation = path->get_orientation() * Matrix(path_orientation);
					}
				}
			}

			entity->set_orientation(orientation);
			entity->set_position(position);
		}

		return is_running(now);
	}

protected:

	// How far along the path the entity is at a time: length is the part of
	// the path the event covers (stop_percent - start_percent).
	SINGLE get_path_percent(U32 now)
	{
		if (length != 0.0f)
		{
			const U32 elapsed = now - event_time;
			SINGLE percent = (SINGLE)elapsed / duration;

			if (param_curve)
			{
				if (pcurve_period > 0)
				{
					percent = param_curve->evaluate_step(elapsed, pcurve_period);
				}
				else
				{
					percent = param_curve->evaluate(percent);
				}
			}

			return percent * length + start_percent;
		}

		return 1.0f;
	}

	void set_properties(const ThornPathAnimEvent& path) override
	{
		start_percent = path.start_percent;
		stop_percent = path.stop_percent;
		length = path.length;
		offset = path.offset;
		up = path.up;
		front = path.front;
	}

	void clear_properties(void) override
	{
		start_percent = 0.0f;
		stop_percent = 1.0f;
		length = 1.0f;
		offset.zero();
		up = kYAxis;
		front = kNZAxis;
	}
};

//--------------------------------------------------------------------------//
// K_EVENT_START_LIGHT_PROP_ANIM
//--------------------------------------------------------------------------//

// entity1 is a light, or a scene (its ambient light).
class LightPropertyAnimEvent : public TypedEvent<ThornLightPropertyAnimEvent, K_EVENT_START_LIGHT_PROP_ANIM>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		if (LightEntity* light = find_entity<LightEntity>(entities, entity1, K_ENTITY_LIGHT))
		{
			start_props = light->get_properties();
		}
		else if (SceneEntity* scene_entity = find_entity<SceneEntity>(entities, entity1, K_ENTITY_SCENE))
		{
			start_props = ThornLightProperties();
			start_props.color = scene_entity->get_ambient();
		}

		set_end_time();

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		if (property_mask)
		{
			ThornLightProperties target = target_props;

			if (entity2 != K_ENTITY_INVALID_INDEX)
			{
				if (LightEntity* light = find_entity<LightEntity>(entities, entity2, K_ENTITY_LIGHT))
				{
					target = light->get_properties();
				}
				else if (SceneEntity* scene_entity = find_entity<SceneEntity>(entities, entity2, K_ENTITY_SCENE))
				{
					target.color = scene_entity->get_ambient();
				}
			}

			if (find_entity<ScriptEntity>(entities, entity1))
			{
				const SINGLE percent = get_percent(now);

				LightEntity* light = find_entity<LightEntity>(entities, entity1, K_ENTITY_LIGHT);
				SceneEntity* scene_entity = find_entity<SceneEntity>(entities, entity1, K_ENTITY_SCENE);

				ThornLightProperties props = ThornLightProperties();

				if (light)
				{
					props = light->props;
				}
				else if (scene_entity)
				{
					props.color = scene_entity->props.ambient;
				}

				animate(props, target, percent);

				if (light)
				{
					light->set_properties(props);
				}
				else if (scene_entity)
				{
					SceneEntityProperties scene_props = scene_entity->props;

					scene_props.ambient = props.color;
					scene_entity->set_properties(scene_props, true);
				}
			}
		}

		return is_running(now);
	}

protected:

	// What cannot be in between changes when the event ends.
	void animate(ThornLightProperties& props, const ThornLightProperties& target, SINGLE percent) const
	{
		const D3DLIGHT8& from = start_props.d3d_light;
		const D3DLIGHT8& to = target.d3d_light;
		D3DLIGHT8& light = props.d3d_light;

		if (property_mask & (1 << K_LIGHT_RANGE))
		{
			light.Range = interpolate(from.Range, to.Range, percent);
		}

		if (property_mask & (1 << K_LIGHT_CUTOFF))
		{
			light.Phi = interpolate(from.Phi, to.Phi, percent);
		}

		if (property_mask & (1 << K_LIGHT_TYPE))
		{
			if (percent >= 1.0f)
			{
				light.Type = to.Type;
			}
		}

		if (property_mask & (1 << K_LIGHT_THETA))
		{
			light.Theta = interpolate(from.Theta, to.Theta, percent);
		}

		if (property_mask & (1 << K_LIGHT_SPECULAR))
		{
			light.Specular.r = interpolate(from.Specular.r, to.Specular.r, percent);
			light.Specular.g = interpolate(from.Specular.g, to.Specular.g, percent);
			light.Specular.b = interpolate(from.Specular.b, to.Specular.b, percent);
		}

		if (property_mask & (1 << K_LIGHT_AMBIENT))
		{
			light.Ambient.r = interpolate(from.Ambient.r, to.Ambient.r, percent);
			light.Ambient.g = interpolate(from.Ambient.g, to.Ambient.g, percent);
			light.Ambient.b = interpolate(from.Ambient.b, to.Ambient.b, percent);
		}

		if (property_mask & (1 << K_LIGHT_DIFFUSE))
		{
			light.Diffuse.r = interpolate(from.Diffuse.r, to.Diffuse.r, percent);
			light.Diffuse.g = interpolate(from.Diffuse.g, to.Diffuse.g, percent);
			light.Diffuse.b = interpolate(from.Diffuse.b, to.Diffuse.b, percent);
		}

		if (property_mask & (1 << K_LIGHT_ATTEN))
		{
			light.Attenuation0 = interpolate(from.Attenuation0, to.Attenuation0, percent);
			light.Attenuation1 = interpolate(from.Attenuation1, to.Attenuation1, percent);
			light.Attenuation2 = interpolate(from.Attenuation2, to.Attenuation2, percent);
		}

		if (property_mask & (1 << K_LIGHT_COLOR))
		{
			props.color.r = interpolate(start_props.color.r, target.color.r, percent);
			props.color.g = interpolate(start_props.color.g, target.color.g, percent);
			props.color.b = interpolate(start_props.color.b, target.color.b, percent);
		}

		if (property_mask & (1 << K_LIGHT_INFINITE))
		{
			if (percent >= 1.0f)
			{
				props.infinite = target.infinite;
			}
		}

		if (property_mask & (1 << K_LIGHT_DIRECTION))
		{
			props.direction = interpolate(start_props.direction, target.direction, percent);
		}

		if (property_mask & (1 << K_LIGHT_ON))
		{
			if (percent >= 1.0f)
			{
				props.on = target.on;
			}
		}
	}

	void set_properties(const ThornLightPropertyAnimEvent& light) override
	{
		property_mask = light.property_mask;
		target_props = light.target_props;
	}

	void clear_properties(void) override
	{
		property_mask = 0;
	}

	ThornLightProperties	start_props = ThornLightProperties();	// the properties of the light when the event started
};

//--------------------------------------------------------------------------//
// K_EVENT_START_CAMERA_PROP_ANIM
//--------------------------------------------------------------------------//

class CameraPropertyAnimEvent : public TypedEvent<ThornCameraPropertyAnimEvent, K_EVENT_START_CAMERA_PROP_ANIM>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		if (CameraEntity* camera = find_entity<CameraEntity>(entities, entity1, K_ENTITY_CAMERA))
		{
			start_props = fetch_properties(camera);
		}

		set_end_time();

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		if (property_mask)
		{
			ThornCameraProperties target = target_props;

			if (entity2 != K_ENTITY_INVALID_INDEX)
			{
				if (CameraEntity* camera = find_entity<CameraEntity>(entities, entity2, K_ENTITY_CAMERA))
				{
					target = fetch_properties(camera);
				}
			}

			if (CameraEntity* camera = find_entity<CameraEntity>(entities, entity1))
			{
				const SINGLE percent = get_percent(now);

				ThornCameraProperties props = camera->props;

				if (property_mask & (1 << K_CAMERA_HFOV))
				{
					props.h_fov = interpolate(start_props.h_fov, target.h_fov, percent);
				}

				if (property_mask & (1 << K_CAMERA_ASPECT))
				{
					props.hvaspect = interpolate(start_props.hvaspect, target.hvaspect, percent);
				}

				if (property_mask & (1 << K_CAMERA_NEAR))
				{
					props.near_plane = interpolate(start_props.near_plane, target.near_plane, percent);
				}

				if (property_mask & (1 << K_CAMERA_FAR))
				{
					props.far_plane = interpolate(start_props.far_plane, target.far_plane, percent);
				}

				camera->set_properties(props);
			}
		}

		return is_running(now);
	}

protected:

	// The current properties of a camera, as the bound camera has them.
	static const ThornCameraProperties& fetch_properties(CameraEntity* camera)
	{
		if (camera->camera_control)
		{
			camera->camera_control->get_h_fov(camera->props.h_fov);
			camera->camera_control->get_near_plane_distance(camera->props.near_plane);
			camera->camera_control->get_far_plane_distance(camera->props.far_plane);
			camera->camera_control->get_v_to_h_aspect_ratio(camera->props.hvaspect);
		}

		return camera->props;
	}

	void set_properties(const ThornCameraPropertyAnimEvent& camera) override
	{
		property_mask = camera.property_mask;
		target_props = camera.target_props;
	}

	void clear_properties(void) override
	{
		property_mask = 0;
	}

	ThornCameraProperties	start_props = ThornCameraProperties();	// the properties of the camera when the event started
};

//--------------------------------------------------------------------------//
// K_EVENT_START_SPATIAL_PROP_ANIM
//--------------------------------------------------------------------------//

// entity1 moves / turns towards the target of the event, or towards entity2
// (a part of it, if the event names one) wherever that is at the time; and it
// can be spun around one of its axes on top of that.
class SpatialPropertyAnimEvent : public TypedEvent<ThornSpatialPropertyAnimEvent, K_EVENT_START_SPATIAL_PROP_ANIM>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		axis_angle = 0.0f;

		if (ScriptEntity* entity = find_entity<ScriptEntity>(entities, entity1))
		{
			start_props.xform.set_position(entity->get_position());
			start_props.xform.set_orientation(entity->get_orientation());
			start_props.orientation.set(entity->get_orientation());
		}

		if (entity2 != K_ENTITY_INVALID_INDEX)
		{
			if (ScriptEntity* target = find_entity<ScriptEntity>(entities, entity2))
			{
				target_props.xform.set_position(target->get_position());
			}
		}

		last_percent = 0.0f;

		set_end_time();

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		if (property_mask)
		{
			const SINGLE percent = get_percent(now);
			const SINGLE step = get_step(percent, last_percent);

			if (ScriptEntity* entity = find_entity<ScriptEntity>(entities, entity1))
			{
				start_props.xform.set_position(entity->get_position());
				start_props.orientation.set(entity->get_orientation());

				if (entity2 != K_ENTITY_INVALID_INDEX)
				{
					if (ScriptEntity* target = find_entity<ScriptEntity>(entities, entity2))
					{
						target_props.xform.set_position(target->get_position());
						target_props.orientation.set(target->get_orientation());

						Transform part_xform;

						if (get_part_transform(target, target_type, target_part, part_xform))
						{
							target_props.xform = part_xform;
							target_props.orientation.set(target_props.xform);
						}
					}
				}

				if (property_mask & (1 << K_SPATIAL_POSITION))
				{
					entity->set_position(interpolate(start_props.xform.get_position(), target_props.xform.get_position(), step));
				}

				if (property_mask & (1 << K_SPATIAL_ORIENTATION))
				{
					entity->set_orientation(Matrix(slerp(start_props.orientation, target_props.orientation, step)));
				}

				if (property_mask & (1 << K_SPATIAL_AXIS_ROTATION))
				{
					// the angle of this step
					const SINGLE angle = percent * axisrot_angle - axis_angle;

					axis_angle += angle;

					Matrix rotation;
					rotation.set_identity();

					// around an axis of the scene, or (the negative axes) around its own
					bool local = true;

					switch (axisrot_axis)
					{
					case kXAxis:
						local = false;
						[[fallthrough]];
					case kNXAxis:
						rotation.x_rotate_left(angle * MUL_DEG_TO_RAD);
						break;

					case kYAxis:
						local = false;
						[[fallthrough]];
					case kNYAxis:
						rotation.y_rotate_left(angle * MUL_DEG_TO_RAD);
						break;

					case kZAxis:
						local = false;
						[[fallthrough]];
					case kNZAxis:
						rotation.z_rotate_left(angle * MUL_DEG_TO_RAD);
						break;
					}

					if (local)
					{
						entity->set_orientation(Matrix(start_props.orientation) * rotation);
					}
					else
					{
						entity->set_orientation(rotation * Matrix(start_props.orientation));
					}
				}
			}
		}

		return is_running(now);
	}

protected:

	void set_properties(const ThornSpatialPropertyAnimEvent& spatial) override
	{
		property_mask = spatial.property_mask;
		target_props.xform = spatial.target_props.xform;

		if (thorn_flags & THORN_QUATERNION_ORIENTATION)
		{
			target_props.orientation = spatial.target_props.orientation;
		}
		else
		{
			target_props.orientation.set(spatial.target_props.xform);
		}

		target_part = assign_string(part, spatial.target_part);
		target_type = spatial.target_type;
		axisrot_angle = spatial.axisrot_angle;
		axisrot_axis = spatial.axisrot_axis;

		axis_angle = 0.0f;
	}

	void clear_properties(void) override
	{
		property_mask = 0;
		target_part = NULL;
		target_type = K_TARGET_ROOT;
		axisrot_angle = 0.0f;
		axisrot_axis = kYAxis;

		axis_angle = 0.0f;
	}

	std::string				part;					// target_part points into this
	ThornSpatialProperties	start_props;			// position and orientation of the entity (as of the last step)
	SINGLE					last_percent = 0.0f;	// how far the event had got at the last step
	SINGLE					axis_angle = 0.0f;		// how far the axis rotation has got, degrees
};

//--------------------------------------------------------------------------//
// K_EVENT_START_AUDIO_PROP_ANIM
//--------------------------------------------------------------------------//

class AudioPropertyAnimEvent : public TypedEvent<ThornAudioPropertyAnimEvent, K_EVENT_START_AUDIO_PROP_ANIM>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		if (SoundEntity* sound = find_entity<SoundEntity>(entities, entity1, K_ENTITY_SOUND))
		{
			sound->get_properties(start_props);
		}

		set_end_time();

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		if (property_mask)
		{
			ThornAudioProperties target = target_props;

			if (entity2 != K_ENTITY_INVALID_INDEX)
			{
				if (SoundEntity* sound = find_entity<SoundEntity>(entities, entity2, K_ENTITY_SOUND))
				{
					target = sound->props;
				}
			}

			if (SoundEntity* sound = find_entity<SoundEntity>(entities, entity1))
			{
				const SINGLE percent = get_percent(now);

				ThornAudioProperties props = sound->props;

				if (property_mask & (1 << K_AUDIO_ATTENUATION))
				{
					props.attenuation = interpolate(start_props.attenuation, target.attenuation, percent);
				}

				if (property_mask & (1 << K_AUDIO_PAN))
				{
					props.pan = interpolate(start_props.pan, target.pan, percent);
				}

				if (property_mask & (1 << K_AUDIO_DMIN))
				{
					props.dmin = interpolate(start_props.dmin, target.dmin, percent);
				}

				if (property_mask & (1 << K_AUDIO_DMAX))
				{
					props.dmax = interpolate(start_props.dmax, target.dmax, percent);
				}

				if (property_mask & (1 << K_AUDIO_AIN))
				{
					props.ain = interpolate(start_props.ain, target.ain, percent);
				}

				if (property_mask & (1 << K_AUDIO_AOUT))
				{
					props.aout = interpolate(start_props.aout, target.aout, percent);
				}

				if (property_mask & (1 << K_AUDIO_ATOUT))
				{
					props.atout = interpolate(start_props.atout, target.atout, percent);
				}

				if (property_mask & (1 << K_AUDIO_RMIX))
				{
					props.rmix = interpolate(start_props.rmix, target.rmix, percent);
				}

				sound->set_properties(props);
			}
		}

		return is_running(now);
	}

protected:

	void set_properties(const ThornAudioPropertyAnimEvent& audio) override
	{
		property_mask = audio.property_mask;
		target_props = audio.target_props;
	}

	void clear_properties(void) override
	{
		property_mask = 0;

		target_props.attenuation = 0.0f;
		target_props.pan = 0.0f;
		target_props.dmin = 50.0f;
		target_props.dmax = 1000.0f;
		target_props.ain = 360;
		target_props.aout = 360;
		target_props.atout = 0.0f;
		target_props.rmix = 0.0f;
	}

	ThornAudioProperties	start_props = ThornAudioProperties();	// the properties of the sound when the event started
};

//--------------------------------------------------------------------------//
// K_EVENT_ATTACH_ENTITY
//--------------------------------------------------------------------------//

// entity1 is attached to entity2 (or to a part of it).
class AttachEntityEvent : public TypedEvent<ThornAttachEntityEvent, K_EVENT_ATTACH_ENTITY>
{
public:

	// Remembers where the entity is relative to its target.
	// As shipped: whatever the flags of the event are (the shipped test of
	// THORN_PARENT_CHILD and THORN_ORIENTATION_RELATIVE is always true).
	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		set_end_time();

		ScriptEntity* entity = find_entity<ScriptEntity>(entities, entity1);
		ScriptEntity* target_entity = find_entity<ScriptEntity>(entities, entity2);

		if (entity && target_entity)
		{
			const Transform target = get_target(target_entity);

			Transform xform;

			xform.set_position(entity->get_position());
			xform.set_orientation(entity->get_orientation());

			offset_xform = target.get_inverse() * xform;
		}

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		ScriptEntity* entity = find_entity<ScriptEntity>(entities, entity1);
		ScriptEntity* target_entity = find_entity<ScriptEntity>(entities, entity2);

		if (entity && target_entity)
		{
			const Transform target = get_target(target_entity);

			if (thorn_flags & THORN_PARENT_CHILD)
			{
				// stays where it was relative to the target when the event started
				const Transform xform = target * offset_xform;

				if (thorn_flags & THORN_UPDATE_POSITION)
				{
					entity->set_position(xform.get_position());
				}

				if (thorn_flags & THORN_UPDATE_ORIENTATION)
				{
					entity->set_orientation(xform.get_orientation());
				}
			}
			else
			{
				if (thorn_flags & THORN_UPDATE_POSITION)
				{
					entity->set_position(target.get_position() + get_offset(target));
				}

				if (thorn_flags & THORN_UPDATE_ORIENTATION)
				{
					if (thorn_flags & THORN_ORIENTATION_RELATIVE)
					{
						const Transform xform = target * offset_xform;

						entity->set_orientation(xform.get_orientation());
					}
					else
					{
						entity->set_orientation(target.get_orientation());
					}
				}
				else if (thorn_flags & THORN_LOOK_AT_ENTITY)
				{
					const Vector look_at = target.get_position() + get_offset(target);
					const Vector direction = look_at - entity->get_position();

					if (direction.magnitude_squared() != 0.0f)
					{
						Matrix orientation;

						orientation.set_identity();
						compute_orientation(orientation, direction, front, up, scene_front, scene_up);

						entity->set_orientation(orientation);
					}
				}
			}
		}

		return is_running(now);
	}

protected:

	// Where the target is, in the space of the scene.
	Transform get_target(ScriptEntity* target_entity) const
	{
		Transform target;

		target.set_position(target_entity->get_position());
		target.set_orientation(target_entity->get_orientation());

		get_part_transform(target_entity, target_type, target_part, target);

		return target;
	}

	// The offset of the event, turned with the target if the event says so.
	Vector get_offset(const Transform& target) const
	{
		if (thorn_flags & THORN_ENTITY_RELATIVE)
		{
			return target.rotate(offset);
		}

		return offset;
	}

	void set_properties(const ThornAttachEntityEvent& attach) override
	{
		offset = attach.offset;
		target_type = attach.target_type;
		up = attach.up;
		front = attach.front;
		target_part = assign_string(part, attach.target_part);
	}

	void clear_properties(void) override
	{
		offset.zero();
		target_type = K_TARGET_ROOT;
		up = kYAxis;
		front = kNZAxis;
		target_part = NULL;
	}

	std::string		part;				// target_part points into this
	Transform		offset_xform;		// where the entity is relative to its target
};

//--------------------------------------------------------------------------//
// K_EVENT_CONNECT_HARDPOINTS
//--------------------------------------------------------------------------//

class ConnectHardpointsEvent : public TypedEvent<ThornConnectHardpointsEvent, K_EVENT_CONNECT_HARDPOINTS>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		set_end_time();

		CompoundEntity* entity = find_entity<CompoundEntity>(entities, entity1);

		if (entity && entity->compound_control)
		{
			return entity->compound_control->connect_hardpoints(*this) == GR_OK;
		}

		return false;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		unused(entities);

		return is_running(now);
	}

	bool stop(ScriptEntityMap& entities) override
	{
		CompoundEntity* entity = find_entity<CompoundEntity>(entities, entity1);

		if (entity && entity->compound_control)
		{
			entity->compound_control->disconnect_hardpoints(*this);
		}

		return false;
	}

protected:

	void set_properties(const ThornConnectHardpointsEvent& connect) override
	{
		hardpoint = assign_string(hardpoint_name, connect.hardpoint);
		parent_hardpoint = assign_string(parent_hardpoint_name, connect.parent_hardpoint);
	}

	void clear_properties(void) override
	{
		hardpoint = NULL;
		parent_hardpoint = NULL;
	}

	std::string		hardpoint_name;			// hardpoint points into this
	std::string		parent_hardpoint_name;	// parent_hardpoint points into this
};

//--------------------------------------------------------------------------//
// K_EVENT_START_SUB_SCENE
//--------------------------------------------------------------------------//

// entity1 is a sub-scene: the script engine that plays it starts.
class SubSceneEvent : public TypedEvent<ThornSubSceneEvent, K_EVENT_START_SUB_SCENE>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		set_end_time();

		SceneEntity* entity = find_entity<SceneEntity>(entities, entity1);

		if (entity && entity->script_control)
		{
			return entity->script_control->start_script((U32)(S64)start_time) == GR_OK;
		}

		return false;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		unused(entities);

		return is_running(now);
	}

	bool stop(ScriptEntityMap& entities) override
	{
		SceneEntity* entity = find_entity<SceneEntity>(entities, entity1);

		if (entity && entity->script_control)
		{
			entity->script_control->stop_script();
		}

		return false;
	}

protected:

	void set_properties(const ThornSubSceneEvent& sub_scene) override
	{
		start_time = sub_scene.start_time;
	}

	void clear_properties(void) override
	{
		start_time = 0.0f;
	}
};

//--------------------------------------------------------------------------//
// K_EVENT_START_PSYS
//--------------------------------------------------------------------------//

// As shipped: the only event that ends after its duration even if it has
// THORN_USE_SCRIPT_DURATION.
class PSysEvent : public TypedEvent<ThornPSysEvent, K_EVENT_START_PSYS>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		PSysEntity* entity = find_entity<PSysEntity>(entities, entity1);

		if (entity && entity->psys_control)
		{
			return entity->psys_control->start_psys() == GR_OK;
		}

		return false;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		unused(entities);

		return is_running(now);
	}

	bool stop(ScriptEntityMap& entities) override
	{
		PSysEntity* entity = find_entity<PSysEntity>(entities, entity1);

		if (entity && entity->psys_control)
		{
			entity->psys_control->stop_psys();
		}

		return false;
	}

protected:

	void set_properties(const ThornPSysEvent& psys) override
	{
		unused(psys);
	}

	void clear_properties(void) override
	{
	}
};

//--------------------------------------------------------------------------//
// K_EVENT_START_PSYS_PROP_ANIM
//--------------------------------------------------------------------------//

class PSysPropertyAnimEvent : public TypedEvent<ThornPSysPropertyAnimEvent, K_EVENT_START_PSYS_PROP_ANIM>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		if (PSysEntity* psys = find_entity<PSysEntity>(entities, entity1, K_ENTITY_PSYS))
		{
			if (psys->psys_control)
			{
				psys->psys_control->get_sparam(psys->sparam);
			}

			start_sparam = psys->sparam;
		}

		set_end_time();

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		if (property_mask)
		{
			SINGLE target = sparam;

			if (entity2 != K_ENTITY_INVALID_INDEX)
			{
				if (PSysEntity* psys = find_entity<PSysEntity>(entities, entity2, K_ENTITY_PSYS))
				{
					target = psys->sparam;
				}
			}

			if (find_entity<ScriptEntity>(entities, entity1))
			{
				const SINGLE percent = get_percent(now);

				if (PSysEntity* psys = find_entity<PSysEntity>(entities, entity1, K_ENTITY_PSYS))
				{
					SINGLE value = psys->sparam;

					// (the only property a particle system has)
					if (property_mask & 1)
					{
						value = interpolate(start_sparam, target, percent);
					}

					psys->set_sparam(value);
				}
			}
		}

		return is_running(now);
	}

protected:

	void set_properties(const ThornPSysPropertyAnimEvent& psys) override
	{
		property_mask = psys.property_mask;
		sparam = psys.sparam;
	}

	void clear_properties(void) override
	{
		property_mask = 0;
		sparam = 0.0f;
	}

	SINGLE			start_sparam = 0.0f;	// the parameter of the particle system when the event started
};

//--------------------------------------------------------------------------//
// K_EVENT_START_FOG_PROP_ANIM
//--------------------------------------------------------------------------//

// The fog of a scene only goes towards the target of the event (there is no
// second entity); what cannot be in between changes when the event ends.
class FogPropertyAnimEvent : public TypedEvent<ThornFogPropertyAnimEvent, K_EVENT_START_FOG_PROP_ANIM>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		if (SceneEntity* scene_entity = find_entity<SceneEntity>(entities, entity1, K_ENTITY_SCENE))
		{
			if (scene_entity->fog_control)
			{
				scene_entity->fog_control->get_fog_properties(scene_entity->props.fog);
			}

			start_props = scene_entity->props.fog;
		}

		set_end_time();

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		if (property_mask && find_entity<ScriptEntity>(entities, entity1))
		{
			const ThornFogProperties& target = target_props;
			const SINGLE percent = get_percent(now);

			if (SceneEntity* scene_entity = find_entity<SceneEntity>(entities, entity1, K_ENTITY_SCENE))
			{
				SceneEntityProperties props = scene_entity->props;

				if (percent >= 1.0f)
				{
					if (property_mask & (1 << K_FOG_ON))
					{
						props.fog.fogon = target.fogon;
					}

					if (property_mask & (1 << K_FOG_TABLE))
					{
						props.fog.fogtable = target.fogtable;
					}

					if (property_mask & (1 << K_FOG_MODE))
					{
						props.fog.fogmode = target.fogmode;
					}
				}

				if (property_mask & (1 << K_FOG_START))
				{
					props.fog.fogstart = interpolate(start_props.fogstart, target.fogstart, percent);
				}

				if (property_mask & (1 << K_FOG_END))
				{
					props.fog.fogend = interpolate(start_props.fogend, target.fogend, percent);
				}

				if (property_mask & (1 << K_FOG_DENSITY))
				{
					props.fog.fogdensity = interpolate(start_props.fogdensity, target.fogdensity, percent);
				}

				if (property_mask & (1 << K_FOG_COLOR))
				{
					props.fog.fogcolor.r = interpolate(start_props.fogcolor.r, target.fogcolor.r, percent);
					props.fog.fogcolor.g = interpolate(start_props.fogcolor.g, target.fogcolor.g, percent);
					props.fog.fogcolor.b = interpolate(start_props.fogcolor.b, target.fogcolor.b, percent);
				}

				scene_entity->set_properties(props, false);
				scene_entity->set_fog(property_mask);
			}
		}

		return is_running(now);
	}

protected:

	void set_properties(const ThornFogPropertyAnimEvent& fog) override
	{
		property_mask = fog.property_mask;
		target_props = fog.target_props;
	}

	void clear_properties(void) override
	{
		property_mask = 0;
	}

	ThornFogProperties	start_props = ThornFogProperties();		// the fog of the scene when the event started
};

//--------------------------------------------------------------------------//
// K_EVENT_START_REVERB_PROP_ANIM
//--------------------------------------------------------------------------//

// As shipped: the only animation that does not know about the period of a
// parameter curve.
class ReverbPropertyAnimEvent : public TypedEvent<ThornReverbPropertyAnimEvent, K_EVENT_START_REVERB_PROP_ANIM>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		if (SceneEntity* scene_entity = find_entity<SceneEntity>(entities, entity1, K_ENTITY_SCENE))
		{
			if (scene_entity->reverb_control)
			{
				scene_entity->reverb_control->get_reverb(start_props.env, start_props.vol, start_props.decay, start_props.damping);
			}
			else
			{
				start_props.env = 0;
				start_props.vol = 0.0f;
				start_props.decay = 1.0f;
				start_props.damping = 1.0f;
			}
		}

		set_end_time();

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		if (property_mask && find_entity<ScriptEntity>(entities, entity1))
		{
			const ThornReverbProperties& target = target_props;
			const SINGLE percent = get_percent(now, false);

			SceneEntity* scene_entity = find_entity<SceneEntity>(entities, entity1, K_ENTITY_SCENE);

			if (scene_entity && scene_entity->reverb_control)
			{
				ThornReverbProperties props = start_props;

				if (percent >= 1.0f)
				{
					if (property_mask & (1 << K_REVERB_ENV))
					{
						props.env = target.env;
					}
				}

				if (property_mask & (1 << K_REVERB_VOL))
				{
					props.vol = interpolate(start_props.vol, target.vol, percent);
				}

				if (property_mask & (1 << K_REVERB_DECAY))
				{
					props.decay = interpolate(start_props.decay, target.decay, percent);
				}

				if (property_mask & (1 << K_REVERB_DAMPING))
				{
					props.damping = interpolate(start_props.damping, target.damping, percent);
				}

				scene_entity->reverb_control->set_reverb(props.env, props.vol, props.decay, props.damping);
			}
		}

		return is_running(now);
	}

protected:

	void set_properties(const ThornReverbPropertyAnimEvent& reverb) override
	{
		property_mask = reverb.property_mask;
		target_props = reverb.target_props;
	}

	void clear_properties(void) override
	{
		property_mask = 0;
	}

	ThornReverbProperties	start_props = ThornReverbProperties();	// the reverb of the scene when the event started
};

//--------------------------------------------------------------------------//
// K_EVENT_START_FLR_HEIGHT_ANIM
//--------------------------------------------------------------------------//

// The floor of entity1 goes towards the height of the event, or towards the
// height entity2 (a part of it, if the event names one) is at at the time.
class FloorHeightAnimEvent : public TypedEvent<ThornFloorHeightAnimEvent, K_EVENT_START_FLR_HEIGHT_ANIM>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		if (CompoundEntity* entity = find_entity<CompoundEntity>(entities, entity1, K_ENTITY_DEFORMABLE))
		{
			if (entity->compound_control)
			{
				entity->compound_control->get_floor_height(start_height);
			}
			else
			{
				start_height = entity->floor_height = entity->data.floor_height;
			}
		}

		if (entity2 != K_ENTITY_INVALID_INDEX)
		{
			if (ScriptEntity* target = find_entity<ScriptEntity>(entities, entity2))
			{
				floor_height = target->get_position().y;
			}
		}

		last_percent = 0.0f;

		set_end_time();

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		const SINGLE percent = get_percent(now);
		const SINGLE step = get_step(percent, last_percent);

		if (CompoundEntity* entity = find_entity<CompoundEntity>(entities, entity1))
		{
			if (entity->compound_control)
			{
				entity->compound_control->get_floor_height(start_height);
			}
			else
			{
				start_height = entity->floor_height;
			}

			if (entity2 != K_ENTITY_INVALID_INDEX)
			{
				if (ScriptEntity* target = find_entity<ScriptEntity>(entities, entity2))
				{
					floor_height = target->get_position().y;

					Transform part_xform;

					if (get_part_transform(target, target_type, target_part, part_xform))
					{
						floor_height = part_xform.translation.y;
					}
				}
			}

			if (entity->compound_control)
			{
				const SINGLE height = interpolate(start_height, floor_height, step);

				entity->compound_control->set_floor_height(height);
				entity->floor_height = height;
			}
		}

		return is_running(now);
	}

protected:

	void set_properties(const ThornFloorHeightAnimEvent& floor) override
	{
		floor_height = floor.floor_height;
		target_part = assign_string(part, floor.target_part);
		target_type = floor.target_type;
	}

	void clear_properties(void) override
	{
		target_part = NULL;
		target_type = K_TARGET_ROOT;
	}

	std::string		part;					// target_part points into this
	SINGLE			start_height = 0.0f;	// the floor height of the entity (as of the last step)
	SINGLE			last_percent = 0.0f;	// how far the event was at the last update
};

//--------------------------------------------------------------------------//
// K_EVENT_SUBTITLE
//--------------------------------------------------------------------------//

// entity1 is who says it: something that can have a subtitle control.
// As shipped: a deformable can, a compound cannot.
class SubtitleEvent : public TypedEvent<ThornSubtitleEvent, K_EVENT_SUBTITLE>
{
public:

	bool start(ScriptEntityMap& entities, U32 now) override
	{
		unused(now);

		if (ISubtitleControl* control = get_control(entities))
		{
			control->start_subtitle(strid);
		}

		set_end_time();

		return true;
	}

	bool update(U32 now, ScriptEntityMap& entities) override
	{
		unused(entities);

		return is_running(now);
	}

	bool stop(ScriptEntityMap& entities) override
	{
		if (ISubtitleControl* control = get_control(entities))
		{
			control->stop_subtitle(strid);
		}

		return false;
	}

protected:

	ISubtitleControl* get_control(ScriptEntityMap& entities) const
	{
		ScriptEntity* entity = find_entity<ScriptEntity>(entities, entity1);

		if (entity == NULL)
		{
			return NULL;
		}

		switch (entity->get_type())
		{
		case K_ENTITY_DEFORMABLE:
			if (CompoundEntity* compound = dynamic_cast<CompoundEntity*>(entity))
			{
				return compound->subtitle_control;
			}
			break;

		case K_ENTITY_CAMERA:
		case K_ENTITY_MONITOR:
			if (CameraEntity* camera = dynamic_cast<CameraEntity*>(entity))
			{
				return camera->subtitle_control;
			}
			break;

		case K_ENTITY_SOUND:
			if (SoundEntity* sound = dynamic_cast<SoundEntity*>(entity))
			{
				return sound->subtitle_control;
			}
			break;

		case K_ENTITY_SCENE:
			if (SceneEntity* scene_entity = dynamic_cast<SceneEntity*>(entity))
			{
				return scene_entity->subtitle_control;
			}
			break;

		default:
			break;
		}

		return NULL;
	}

	void set_properties(const ThornSubtitleEvent& subtitle) override
	{
		strid = subtitle.strid;
	}

	void clear_properties(void) override
	{
	}
};

//--------------------------------------------------------------------------//
// Making events
//--------------------------------------------------------------------------//

template <class Event>
static ScriptEvent* make_event(const ThornEvent& event)
{
	Event* object = new Event;

	object->set_data(event);
	object->event_id = object->id;

	return object;
}

ScriptEvent* create_script_event(ThornEventType type, const ThornEvent& event)
{
	switch (type)
	{
	case K_EVENT_USER_EVENT:				return make_event<UserEvent>(event);
	case K_EVENT_SET_CAMERA:				return make_event<SetCameraEvent>(event);
	case K_EVENT_START_SOUND:				return make_event<SoundEvent>(event);
	case K_EVENT_START_LIGHT_PROP_ANIM:		return make_event<LightPropertyAnimEvent>(event);
	case K_EVENT_START_CAMERA_PROP_ANIM:	return make_event<CameraPropertyAnimEvent>(event);
	case K_EVENT_START_PATH_ANIMATION:		return make_event<PathAnimEvent>(event);
	case K_EVENT_START_SPATIAL_PROP_ANIM:	return make_event<SpatialPropertyAnimEvent>(event);
	case K_EVENT_ATTACH_ENTITY:				return make_event<AttachEntityEvent>(event);
	case K_EVENT_CONNECT_HARDPOINTS:		return make_event<ConnectHardpointsEvent>(event);
	case K_EVENT_START_MOTION:				return make_event<MotionEvent>(event);
	case K_EVENT_START_IK:					return make_event<IKEvent>(event);
	case K_EVENT_START_SUB_SCENE:			return make_event<SubSceneEvent>(event);
	case K_EVENT_START_PSYS:				return make_event<PSysEvent>(event);
	case K_EVENT_START_PSYS_PROP_ANIM:		return make_event<PSysPropertyAnimEvent>(event);
	case K_EVENT_START_AUDIO_PROP_ANIM:		return make_event<AudioPropertyAnimEvent>(event);
	case K_EVENT_START_FOG_PROP_ANIM:		return make_event<FogPropertyAnimEvent>(event);
	case K_EVENT_START_REVERB_PROP_ANIM:	return make_event<ReverbPropertyAnimEvent>(event);
	case K_EVENT_START_FLR_HEIGHT_ANIM:		return make_event<FloorHeightAnimEvent>(event);
	case K_EVENT_SUBTITLE:					return make_event<SubtitleEvent>(event);
	default:								return NULL;
	}
}
