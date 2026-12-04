#include <string.h>

#include <Common/Common.h>
#include <Common/HardpointSummary.h>
#include <DALib/DALib.h>
#include <Deformable2/IDeformable.h>
#include <EngBase/IAnim.h>
#include <EngBase/IHardpoint.h>

#include "gf/CharacterInfo.h"
#include "gf/Script.h"
#include "gf/ScriptDeformable.h"

/*
 * gf/ScriptDeformable.cpp
 *
 * A deformable entity of a script, one of its actors: a character of the
 * room that the script moves. The motions play on the character's deformable
 * (Deformable2) with the animation script sets of the character script
 * manager (gf/CharacterInfo.h); the IK aims follow targets the script moves;
 * the frame and floor height, the parts' and hardpoints' transforms and the
 * hardpoint connections are the character's. A sound entity finds its
 * speaker among the actors (get_speaker).
 */

namespace
{
	// The IK event's flag that makes the aim overlay the running motions.
	constexpr U32 THORN_IK_OVERLAY = 0x80;
}

DeformMotion::DeformMotion()
	: inst(-1), id(0), event_id(-1), active(false)
{
}

DeformAim::DeformAim()
{
	handle = nullptr;
	ik_id = 0;
	target.set_identity();
	active = false;
	started = false;
}

Thorn_Deformable::Thorn_Deformable(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	character = nullptr;
	name = nullptr;
	floor_height = 0;
}

void Thorn_Deformable::stop()
{
	malloc_strfree(&name);

	for (DeformMotion& motion : motions)
	{
		if (motion.active)
		{
			DALib::Deform->stop_single_motion(get_deformable(), motion.inst);
			CharacterInfo_GetManager()->release_scripts(motion.id);
			motion.inst = -1;
			motion.id = 0;
			motion.event_id = -1;
			motion.active = false;
		}
	}

	for (DeformAim& aim : aims)
	{
		if (aim.active)
		{
			if (aim.started)
			{
				DALib::Deform->end_aim(get_deformable(), aim.handle);
			}
			aim.active = false;
		}
	}

	if (character != nullptr)
	{
		character->light_group = 0;
		character->sort_group = 0;
		character->render_type = 0;
		character->end_scripted(script->keep_script);
	}
}

GENRESULT Thorn_Deformable::update(U32 deltaTime)
{
	character->update(static_cast<int>(deltaTime) * 0.001);
	return GR_OK;
}

GENRESULT Thorn_Deformable::start_motion(const ThornMotionEvent& event)
{
	const unsigned int id = CreateID(event.script_name);

	int slot = -1;
	for (int i = 0; i < MAX_DEFORM_MOTIONS; i++)
	{
		if (!motions[i].active)
		{
			slot = i;
			motions[i].event_id = event.event_id;
			motions[i].id = id;
			motions[i].active = true;
			break;
		}
	}
	if (slot == -1)
	{
		return GR_GENERIC;
	}

	const SCRIPT_SET_ARCH scripts = CharacterInfo_GetManager()->load_scripts(id);
	if (scripts == -1)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Animation (%s) does not exist, skipping\n", __FILE__, __LINE__, event.script_name);
		return GR_OK;
	}

	GENRESULT result = DALib::Deform->start_motion(get_deformable(), motions[slot].inst, scripts, event.script_name,
		event.start_time, event.transition_duration, event.time_scale, event.weight, event.event_flags, event.heading, nullptr);
	character->add_motion(motions[slot].inst);

	if (event.locked_bone != nullptr)
	{
		const INSTANCE_INDEX bone = character->find_part(event.locked_bone);
		if (bone != -1)
		{
			result = DALib::Anim->exclude_instance(bone);
			if (result)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to block bone %s for animation %s, bone may already be locked\n",
					__FILE__, __LINE__, event.locked_bone, event.script_name);
			}
		}
	}
	return result;
}

GENRESULT Thorn_Deformable::stop_motion(const ThornMotionEvent& event)
{
	int slot = -1;
	for (int i = 0; i < MAX_DEFORM_MOTIONS; i++)
	{
		if (motions[i].active && motions[i].event_id == event.event_id)
		{
			slot = i;
			break;
		}
	}

	if (event.locked_bone != nullptr)
	{
		const INSTANCE_INDEX bone = character->find_part(event.locked_bone);
		if (bone != -1)
		{
			DALib::Anim->include_instance(bone);
		}
	}

	if (slot == -1)
	{
		return GR_OK;
	}
	DeformMotion& motion = motions[slot];
	character->remove_motion(motion.inst);
	if (motion.active)
	{
		DALib::Deform->stop_single_motion(get_deformable(), motion.inst);
		CharacterInfo_GetManager()->release_scripts(motion.id);
		motion.inst = -1;
		motion.id = 0;
		motion.event_id = -1;
		motion.active = false;
	}
	return GR_OK;
}

GENRESULT Thorn_Deformable::start_ik(const ThornIKEvent& event, const Vector& ik_pos, const Matrix& ik_orient)
{
	const INSTANCE_INDEX end_effector = character->find_part(event.end_effector);
	const INSTANCE_INDEX root = ThornScript_GetAncestor(end_effector, event.count_to_root);
	if (end_effector == -1 || root == -1)
	{
		return GR_GENERIC;
	}

	const int slot = alloc_aim(event.ik_id, csys.trans_from_frame(ik_pos), csys.trans_from_frame(ik_orient));
	if (slot == -1)
	{
		return GR_GENERIC;
	}

	DeformAim& aim = aims[slot];
	AimDesc desc("", root, end_effector, &aim.target.pos, &aim.target.orient);
	desc.flags = event.event_flags;
	desc.set_damping(event.damping_factor);
	if (event.point_at)
	{
		desc.flags |= AimDesc::AD_EE_ORIENT;
		if (event.count_to_root == 1)
		{
			desc.flags |= AimDesc::AD_IGNORE_LIMITS;
		}
	}
	if (event.move_to)
	{
		desc.flags |= AimDesc::AD_EE_POS;
	}
	if (event.event_flags & THORN_IK_OVERLAY)
	{
		desc.flags |= AimDesc::AD_OVERLAY;
	}

	const GENRESULT result = DALib::Deform->start_aim(get_deformable(), aim.handle, desc, event.transition_duration);
	character->add_aim(aim.handle);
	aim.started = result == GR_OK;
	return aim.started ? GR_OK : GR_GENERIC;
}

GENRESULT Thorn_Deformable::update_ik(const ThornIKEvent& event, const Vector& ik_pos, const Matrix& ik_orient)
{
	int slot = -1;
	for (int i = 0; i < MAX_DEFORM_AIMS; i++)
	{
		if (aims[i].active && aims[i].ik_id == event.ik_id)
		{
			slot = i;
			break;
		}
	}

	if (slot == -1 || !aims[slot].started)
	{
		return GR_GENERIC;
	}
	aims[slot].target.pos = csys.trans_from_frame(ik_pos);
	aims[slot].target.orient = csys.trans_from_frame(ik_orient);
	return GR_OK;
}

GENRESULT Thorn_Deformable::stop_ik(const ThornIKEvent& event)
{
	int slot = -1;
	for (int i = 0; i < MAX_DEFORM_AIMS; i++)
	{
		if (aims[i].active && aims[i].ik_id == event.ik_id)
		{
			slot = i;
			break;
		}
	}

	if (slot == -1)
	{
		return GR_GENERIC;
	}
	DeformAim& aim = aims[slot];
	character->remove_aim(aim.handle);
	GENRESULT result = GR_GENERIC;
	if (aim.active)
	{
		if (aim.started)
		{
			result = DALib::Deform->end_aim(get_deformable(), aim.handle);
		}
		aim.active = false;
	}
	return result;
}

// The transform of the root, of a part or of a hardpoint, in the scene.
GENRESULT Thorn_Deformable::get_part_transform(U32 target_type, const char* target_part, Transform& transform)
{
	Vector position(0.0f, 0.0f, 0.0f);
	Matrix orientation;
	orientation.set_identity();

	if (target_type == K_TARGET_ROOT)
	{
		const INSTANCE_INDEX instance = character->get_instance();
		if (instance == -1)
		{
			return GR_GENERIC;
		}
		position = DALib::Engine->get_position(instance);
		orientation = DALib::Engine->get_orientation(instance);
	}
	else if (target_type == K_TARGET_PART)
	{
		const INSTANCE_INDEX instance = character->find_part(target_part);
		if (instance == -1)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Invalid part name %s in get_sub_part_transform()\n", __FILE__, __LINE__, target_part);
			return GR_GENERIC;
		}
		position = DALib::Engine->get_position(instance);
		orientation = DALib::Engine->get_orientation(instance);
	}
	else if (target_type == K_TARGET_HARDPOINT)
	{
		const HardpointSummary& hardpoints = character->hardpoints;
		const int hardpoint = hardpoints.find_name(target_part);
		if (hardpoint == -1)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Invalid hardpoint name %s in get_sub_part_transform()\n", __FILE__, __LINE__, target_part);
			return GR_GENERIC;
		}
		const INSTANCE_INDEX instance = hardpoints.get_instance(hardpoint);
		const HardpointInfo& info = hardpoints.get_info(hardpoint);
		Csys part;
		part.pos = DALib::Engine->get_position(instance);
		part.orient = DALib::Engine->get_orientation(instance);
		position = part.trans_from_frame(info.point);
		orientation = part.trans_from_frame(info.orientation);
	}

	transform.translation = csys.trans_to_frame(position);
	static_cast<Matrix&>(transform) = csys.trans_to_frame(orientation);
	return GR_OK;
}

GENRESULT Thorn_Deformable::set_position(const Vector& position)
{
	DALib::Deform->set_position(get_deformable(), csys.trans_from_frame(position));
	return GR_OK;
}

GENRESULT Thorn_Deformable::set_orientation(const Matrix& orientation)
{
	DALib::Deform->set_orientation(get_deformable(), csys.trans_from_frame(orientation));
	return GR_OK;
}

GENRESULT Thorn_Deformable::set_transform(const Transform& transform)
{
	DALib::Deform->set_position(get_deformable(), csys.trans_from_frame(transform.translation));
	DALib::Deform->set_orientation(get_deformable(), csys.trans_from_frame(static_cast<const Matrix&>(transform)));
	return GR_OK;
}

GENRESULT Thorn_Deformable::get_position(Vector& position)
{
	position = csys.trans_to_frame(DALib::Engine->get_position(character->get_instance()));
	return GR_OK;
}

GENRESULT Thorn_Deformable::get_orientation(Matrix& orientation)
{
	orientation = csys.trans_to_frame(DALib::Engine->get_orientation(character->get_instance()));
	return GR_OK;
}

GENRESULT Thorn_Deformable::get_transform(Transform& transform)
{
	const INSTANCE_INDEX instance = character->get_instance();
	transform.translation = csys.trans_to_frame(DALib::Engine->get_position(instance));
	static_cast<Matrix&>(transform) = csys.trans_to_frame(DALib::Engine->get_orientation(instance));
	return GR_OK;
}

GENRESULT Thorn_Deformable::set_floor_height(SINGLE height)
{
	floor_height = height;
	const Vector floor = csys.trans_from_frame(Vector(0.0f, floor_height, 0.0f));
	character->set_floor_height(floor.y);
	return GR_OK;
}

GENRESULT Thorn_Deformable::get_floor_height(SINGLE& height)
{
	height = floor_height;
	return GR_OK;
}

// The character is the event's parent entity: its hardpoint takes the
// child's.
GENRESULT Thorn_Deformable::connect_hardpoints(const ThornConnectHardpointsEvent& event)
{
	connect(event.entity_index2, event.parent_hardpoint, event.entity_index1, event.hardpoint);
	script->set_connected(event.entity_index1, true);
	return GR_OK;
}

GENRESULT Thorn_Deformable::disconnect_hardpoints(const ThornConnectHardpointsEvent& event)
{
	disconnect(event.entity_index2, event.parent_hardpoint, event.entity_index1, event.hardpoint);
	script->set_connected(event.entity_index1, false);
	return GR_OK;
}

bool Thorn_Deformable::get_speaker(const char* name, U32* voice, CharacterObject** character)
{
	if (name == nullptr || _stricmp(this->name, name) != 0)
	{
		return false;
	}
	*voice = this->character->properties.voice;
	*character = this->character;
	return true;
}

Csys Thorn_Deformable::get_frame()
{
	const INSTANCE_INDEX instance = character->get_instance();
	Csys frame;
	frame.pos = DALib::Engine->get_position(instance);
	frame.orient = DALib::Engine->get_orientation(instance);
	return frame;
}

HANDLE Thorn_Deformable::get_deformable()
{
	return character->model.deformable;
}

void Thorn_Deformable::set_scene(Thorn_Scene* scene)
{
	character->scene = scene;
}

void Thorn_Deformable::set_lighting(bool lit_ambient, bool lit_dynamic, bool fog, bool running_lights)
{
	character->ambient_lit = lit_ambient;
	character->lit = lit_dynamic;
	character->fog = fog;
	character->running_lights = running_lights;
}
