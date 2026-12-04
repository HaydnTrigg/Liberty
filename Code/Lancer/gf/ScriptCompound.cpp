#include <string.h>

#include <EngBase/IHardpoint.h>

#include "gf/Script.h"
#include "gf/ScriptCompound.h"
#include "supt/SupportObject.h"

/*
 * gf/ScriptCompound.cpp
 *
 * A compound entity of a script: the engine instance of a model with its
 * animation scripts. The script's frame of the entity is composed with the
 * model's origin to give the instance's transform; the motions of the
 * script's events run as the model's animation scripts.
 */

Thorn_Compound::Thorn_Compound(const Csys& csys, const Csys& origin, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	object = nullptr;
	instance = -1;
	scripts = -1;
	category = -1;
	this->origin = origin;
	frame.set_identity();
	reset_motions();
	hardpoints.clear();
}

void Thorn_Compound::stop()
{
	hardpoints.destroy();

	for (int i = 0; i < MAX_COMPOUND_MOTIONS; i++)
	{
		if (motion_used[i])
		{
			remove_motion(i);
		}
	}
	reset_motions();

	// The object back to the room's defaults.
	if (object != nullptr)
	{
		object->light_group = 3;
		object->sort_group = 0;
		object->render_type = 0;
		object->running_lights = false;
	}
}

void Thorn_Compound::set_instance(INSTANCE_INDEX instance)
{
	this->instance = instance;
	hardpoints.destroy();
	hardpoints.analyze_instance(instance);
}

void Thorn_Compound::reset_motions()
{
	for (int i = 0; i < MAX_COMPOUND_MOTIONS; i++)
	{
		motion[i] = -1;
		motion_event[i] = -1;
		motion_used[i] = false;
	}
}

GENRESULT Thorn_Compound::start_motion(const ThornMotionEvent& event)
{
	if (scripts != -1)
	{
		const int slot = add_motion(event.event_id);
		if (slot == -1)
		{
			return GR_GENERIC;
		}
		motion[slot] = DALib::Anim->create_script_inst(scripts, instance, event.script_name, 0, 0);
		if (motion[slot] != -1)
		{
			DALib::Anim->script_start(motion[slot], event.event_flags, event.start_time, event.time_scale,
				event.transition_duration, event.weight, event.translation_scale, 0);
		}
	}
	return GR_OK;
}

GENRESULT Thorn_Compound::stop_motion(const ThornMotionEvent& event)
{
	if (scripts != -1)
	{
		int slot = -1;
		for (int i = 0; i < MAX_COMPOUND_MOTIONS; i++)
		{
			if (motion_used[i] && motion_event[i] == event.event_id)
			{
				slot = i;
				break;
			}
		}

		if (slot != -1)
		{
			remove_motion(slot);
		}
	}
	return GR_OK;
}

GENRESULT Thorn_Compound::set_position(const Vector& position)
{
	frame.pos = position;
	const Vector pos = frame.pos + frame.orient * origin.pos;
	DALib::Engine->set_position(instance, csys.trans_from_frame(pos));
	DALib::Engine->update_instance(instance, 0, 0);
	return GR_OK;
}

GENRESULT Thorn_Compound::set_orientation(const Matrix& orientation)
{
	frame.orient = orientation;
	const Matrix orient = frame.orient * origin.orient;
	DALib::Engine->set_orientation(instance, csys.trans_from_frame(orient));
	DALib::Engine->update_instance(instance, 0, 0);
	return GR_OK;
}

GENRESULT Thorn_Compound::set_transform(const Transform& transform)
{
	frame.pos = transform.translation;
	frame.orient = transform;
	const Vector pos = frame.pos + frame.orient * origin.pos;
	const Matrix orient = frame.orient * origin.orient;
	DALib::Engine->set_position(instance, csys.trans_from_frame(pos));
	DALib::Engine->set_orientation(instance, csys.trans_from_frame(orient));
	DALib::Engine->update_instance(instance, 0, 0);
	return GR_OK;
}

GENRESULT Thorn_Compound::get_position(Vector& position)
{
	const Vector pos = csys.trans_to_frame(DALib::Engine->get_position(instance));
	const Matrix orient = csys.trans_to_frame(DALib::Engine->get_orientation(instance));
	const Matrix frame_orient = orient * origin.orient.get_transpose();
	position = pos - frame_orient * origin.pos;
	return GR_OK;
}

GENRESULT Thorn_Compound::get_orientation(Matrix& orientation)
{
	const Matrix orient = csys.trans_to_frame(DALib::Engine->get_orientation(instance));
	orientation = orient * origin.orient.get_transpose();
	return GR_OK;
}

GENRESULT Thorn_Compound::get_transform(Transform& transform)
{
	const Vector pos = csys.trans_to_frame(DALib::Engine->get_position(instance));
	const Matrix orient = csys.trans_to_frame(DALib::Engine->get_orientation(instance));
	const Matrix frame_orient = orient * origin.orient.get_transpose();
	transform.translation = pos - frame_orient * origin.pos;
	static_cast<Matrix&>(transform) = frame_orient;
	return GR_OK;
}

// The transform of the root (or a part named "root" or "")
// or of a hardpoint; other parts are not implemented.
GENRESULT Thorn_Compound::get_part_transform(U32 target_type, const char* target_part, Transform& transform)
{
	if (target_type == K_TARGET_ROOT || (target_type == K_TARGET_PART && (_stricmp(target_part, "root") == 0 || _stricmp(target_part, "") == 0)))
	{
		return get_root_transform(transform);
	}

	if (target_type == K_TARGET_HARDPOINT)
	{
		const int index = hardpoints.find_name(target_part);
		if (index == -1)
		{
			return GR_GENERIC;
		}

		const INSTANCE_INDEX part = hardpoints.get_instance(index);
		const HardpointInfo& info = hardpoints.get_info(index);
		const Vector pos = DALib::Engine->get_position(part);
		const Matrix orient = DALib::Engine->get_orientation(part);
		transform.translation = pos + orient * info.point;
		static_cast<Matrix&>(transform) = orient * info.orientation;
		return GR_OK;
	}

	if (target_type == K_TARGET_PART && target_part != nullptr && *target_part == 0)
	{
		GENERAL_WARNING("Petal bug:  Script wants target_type = PART with target_name = <null>\n");
		return GR_OK;
	}

	GENERAL_ERROR("Thorn requested a sub_part for which the implementation is not written");
	return GR_OK;
}

GENRESULT Thorn_Compound::connect_hardpoints(const ThornConnectHardpointsEvent& event)
{
	connect(event.entity_index1, event.hardpoint, event.entity_index2, event.parent_hardpoint);
	script->set_connected(event.entity_index1, true);
	return GR_OK;
}

GENRESULT Thorn_Compound::disconnect_hardpoints(const ThornConnectHardpointsEvent& event)
{
	disconnect(event.entity_index1, event.hardpoint, event.entity_index2, event.parent_hardpoint);
	script->set_connected(event.entity_index1, false);
	return GR_OK;
}

void Thorn_Compound::set_scene(Thorn_Scene* scene)
{
	if (object != nullptr && owned)
	{
		object->scene = scene;
	}
}

void Thorn_Compound::set_lighting(bool lit_ambient, bool lit_dynamic, bool fog, bool running_lights)
{
	if (object != nullptr)
	{
		object->ambient_lit = lit_ambient;
		object->lit = lit_dynamic;
		object->fog = fog;
		object->running_lights = running_lights;
	}
}
