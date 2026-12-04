#include <string.h>

#include <vector>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include "CObject.h"
#include "CRemotePhysicsController.h"
#include "CSimple.h"
#include "Common.h"
#include "CommonInternal.h"
#include "PhySys.h"
#include "PhySysIVP.h"
#include "PhySysInternal.h"

/*
 * PhyObj.cpp
 *
 * The physics of one game object, through its IVP object
 * (CObject::physical) and that object's core: mass, inertia, damping,
 * velocities and impulses, the collision group and state, the bounding
 * radius, attaching parts to the IVP object of their root and detaching
 * them, beaming an object with the objects below it, the remote controller
 * of a client's ship (RCBegin / RCSet / RCEnd). Then PhySys::Controller, a
 * controller of the cores of registered objects, and the performance
 * counter of the environments.
 *
 * CObject::animTechnique (CObject::AnimTechnique) says how the physics moves
 * an object: on its own, as a part with a golem controller, or as a part
 * attached to its root's IVP object.
 */

namespace
{
	// The radius of the object's own IVP object around its mass centre, its
	// extra radius included (as IVP_Real_Object::recalc_core_radius works it
	// out). False outside the physics simulation; true and no radius for a
	// phantom.
	bool GetIVPRadius(const CObject* object, float& radius)
	{
		if (!object->physical)
		{
			return false;
		}
		if (object->physical->get_controller_phantom())
		{
			return true;
		}

		IVP_FLOAT rad;
		IVP_FLOAT rad_dev;
		switch (object->physical->get_type())
		{
		case IVP_POLYGON:
		{
			IVP_SurfaceManager* surface_manager = reinterpret_cast<IVP_SurfaceManager*>(object->multipart);
			IVP_U_Point center;
			surface_manager->get_mass_center(&center);
			surface_manager->get_radius_and_radius_dev_to_given_center(&center, &rad, &rad_dev);
			break;
		}

		case IVP_BALL:
			rad = object->physical->get_shift_core_f_object()->real_length();
			break;

		default:
			ivp_fatal_error();
		}

		radius = rad + object->physical->get_extra_radius();
		return true;
	}

	float ChildrenRadiusR(const Vector& center, const CObject* owner, INSTANCE_INDEX instance, bool children, bool attached);

	// The radius around the mass centre that holds the object, by its
	// anim_technique (attached: the caller's radius came from its IVP
	// object), and with children the objects below it.
	float RadiusR(const CObject* object, bool children, bool attached, Vector& center)
	{
		float radius = 0.0f;
		bool own = false;

		switch (object->animTechnique)
		{
		case CObject::ANIM_OWN_OBJECT:
			if (object->phantoms.empty())
			{
				radius = object->physical->get_geom_radius();
			}
			else
			{
				GetIVPRadius(object, radius);
				own = true;
			}
			break;

		case CObject::ANIM_GOLEM:
			if (children)
			{
				radius = object->physical->get_geom_radius();
			}
			break;

		case CObject::ANIM_ATTACHED:
			if (attached)
			{
				GetIVPRadius(object, radius);
				own = true;
			}
			break;

		default:
			COMMON_ERROR("%s", "PhySys::GetRadiusR(): Unknown anim_technique!");
			break;
		}

		center = PhySys::GetCenterOfMass(object);
		if (!children && !own)
		{
			return radius;
		}

		const float r = ChildrenRadiusR(center, object, object->index, children, own);
		return r > radius ? r : radius;
	}

	// The farthest reach of the objects below the instance from the centre;
	// the instances of the owner itself are walked through.
	float ChildrenRadiusR(const Vector& center, const CObject* owner, INSTANCE_INDEX instance, bool children, bool attached)
	{
		float radius = 0.0f;

		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
		{
			const CObject* object = reinterpret_cast<const CObject*>(DALib::Engine->get_user_data(child));
			float r;

			if (object != owner)
			{
				Vector child_center;
				const float child_radius = RadiusR(object, children, attached, child_center);
				r = child_radius + (child_center - center).magnitude();
			}
			else
			{
				r = ChildrenRadiusR(center, owner, child, children, attached);
			}

			if (r > radius)
			{
				radius = r;
			}
		}

		return radius;
	}

	// An object below another while it is detached, with the collision state
	// it had.
	struct CollisionState
	{
		CObject* object;
		bool enabled;
	};

	typedef std::vector<CollisionState> CollisionStates;

	// The object's IVP object leaves the one it is attached to, made with the
	// parameters; its anim_technique becomes 0.
	void DetachOne(CObject* object, const PhySys::DetachParms& parms)
	{
		if (object->physical)
		{
			IVP_Template_Real_Object templ;

			if (parms.collisionGroup[0])
			{
				templ.set_nocoll_group_ident(parms.collisionGroup);
			}
			templ.mass = parms.mass;
			if (parms.hasInertia)
			{
				templ.rot_inertia_is_factor = IVP_FALSE;
				templ.rot_inertia.set(parms.inertia.x, parms.inertia.y, parms.inertia.z);
				templ.auto_check_rot_inertia = 0.0f;
			}
			templ.physical_unmoveable = IVP_FALSE;
			templ.speed_damp_factor = parms.linearDamping;
			templ.rot_speed_damp_factor = IVP_U_Point(parms.angularDamping.x, parms.angularDamping.y, parms.angularDamping.z);
			templ.material = PhySys::material;
			if (object->physical->get_type() == IVP_BALL)
			{
				templ.extra_radius = object->physical->extra_radius;
			}
			IVP_Object_Attach::detach_object(object->physical, &templ);
		}

		object->animTechnique = CObject::ANIM_OWN_OBJECT;
	}

	// Each object below the instance that is not the owner: its collision
	// state saved and switched off, detached with the default parameters,
	// then the objects below it.
	void DetachChildrenR(INSTANCE_INDEX instance, CObject* owner, CollisionStates& states)
	{
		if (instance == INVALID_INSTANCE_INDEX)
		{
			return;
		}

		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
		{
			CObject* object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(child));

			if (object && object != owner)
			{
				states.push_back({ object, PhySys::GetCollisionState(object) });
				PhySys::SetCollisionState(object, false);
				DetachOne(object, PhySys::DetachParms());
				DetachChildrenR(child, object, states);
			}
			else
			{
				DetachChildrenR(child, owner, states);
			}
		}
	}

	void RestoreCollisionStates(const CollisionStates& states)
	{
		for (const CollisionState& state : states)
		{
			PhySys::SetCollisionState(state.object, state.enabled);
		}
	}

	// The object's IVP object attached to the root's, with the root's
	// collision group.
	void AttachOne(CObject* root, CObject* object)
	{
		if (root->physical && object->physical)
		{
			strncpy(object->physical->nocoll_group_ident, root->physical->nocoll_group_ident, IVP_NO_COLL_GROUP_STRING_LEN);
			IVP_Object_Attach::attach_object(root->physical, object->physical);
			object->animTechnique = CObject::ANIM_ATTACHED;
		}
	}

	// The objects below the instance that are not the owner, and the objects
	// below them.
	void AttachChildrenR(INSTANCE_INDEX instance, CObject* root, CObject* owner)
	{
		if (instance == INVALID_INSTANCE_INDEX)
		{
			return;
		}

		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
		{
			CObject* object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(child));

			if (object && object != owner)
			{
				AttachOne(root, object);
				AttachChildrenR(child, root, object);
			}
			else
			{
				AttachChildrenR(child, root, owner);
			}
		}
	}

	// The object's IVP object, its phantoms (where they are relative to the
	// object) and its instance go to the transform; the joints below it
	// follow.
	void BeamOne(CObject* object, const Transform& transform, bool optimize)
	{
		IVP_U_Point position;
		to_ivp(position, transform.translation);
		IVP_U_Quat rotation;
		to_ivp(rotation, Quaternion(transform));

		object->physical->beam_object_to_new_position(&rotation, &position, optimize ? IVP_TRUE : IVP_FALSE);
		if (!object->phantoms.empty())
		{
			const Matrix inverse = object->get_orientation().get_transpose();

			for (void* phantom : object->phantoms)
			{
				Vector p;
				PhySys::GetPhantomPosition(phantom, p);
				PhySys::SetPhantomPosition(phantom, transform * (inverse * (p - object->get_position())));
			}
		}

		object->set_transform(transform);
		PhySys::UpdateJointsR(object->get_index(), object);
	}

	// The objects below the instance keep their place relative to the
	// object: 'inverse' is the object's old transform inverted, 'transform'
	// its new one.
	void BeamChildrenR(CObject* object, INSTANCE_INDEX instance, const Transform& transform, const Transform& inverse, bool optimize)
	{
		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
		{
			CObject* child_object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(child));

			if (child_object == object)
			{
				BeamChildrenR(object, child, transform, inverse, optimize);
				continue;
			}

			const Transform new_transform = transform * (inverse * child_object->get_transform());

			if (child_object->animTechnique == CObject::ANIM_GOLEM)
			{
				BeamOne(child_object, new_transform, optimize);
			}
			else if (child_object->animTechnique == CObject::ANIM_ATTACHED)
			{
				child_object->set_transform(new_transform);
				PhySys::UpdateJointsR(child, child_object);
			}
			else
			{
				COMMON_ERROR("%s", "Unknown anim_technique in PhySys::_BeamR_Children()");
			}

			BeamChildrenR(child_object, child, transform, inverse, optimize);
		}
	}

	// The objects below the instance that are not the owner; the instances
	// of the owner itself are walked through.
	void DeactivateChildrenR(CObject* owner, INSTANCE_INDEX instance)
	{
		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
		{
			CObject* object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(child));

			if (object != owner)
			{
				PhySys::DeactivatePhysicsR(object);
			}
			else
			{
				DeactivateChildrenR(object, child);
			}
		}
	}

	IVP_U_Float_Point to_ivp_float(const Vector& v)
	{
		IVP_U_Float_Point p;
		p.set(v.x, v.y, v.z);
		return p;
	}
}

// The inertia stays: it goes back with the new mass as its fourth value.
void PhySys::SetMass(CObject* object, float mass)
{
	IVP_U_Float_Point inertia = *object->physical->get_core()->get_rot_inertia();

	inertia.hesse_val = mass;
	object->physical->change_mass(mass);
	object->physical->get_core()->set_rotation_inertia(&inertia);
}

float PhySys::GetMass(const CObject* object)
{
	return object->physical->get_core()->get_mass();
}

// The mass (the inertia's fourth value) stays.
void PhySys::SetMomentOfInertia(CObject* object, const Vector& inertia)
{
	IVP_U_Float_Point p = to_ivp_float(inertia);

	p.hesse_val = object->physical->get_core()->get_mass();
	object->physical->get_core()->set_rotation_inertia(&p);
}

Vector PhySys::GetMomentOfInertia(const CObject* object)
{
	return to_vector(*object->physical->get_core()->get_rot_inertia());
}

float PhySys::GetRadiusR(const CObject* object, bool children, Vector& center)
{
	return RadiusR(object, children, true, center);
}

// The surface's mass centre in the world; the IVP object's origin without a
// surface manager.
Vector PhySys::GetCenterOfMass(const CObject* object)
{
	IVP_U_Matrix m_world_f_object;
	object->physical->get_m_world_f_object_AT(&m_world_f_object);

	IVP_SurfaceManager* surface_manager = reinterpret_cast<IVP_SurfaceManager*>(object->multipart);
	IVP_U_Point center_ws;
	if (surface_manager)
	{
		IVP_U_Point center;
		surface_manager->get_mass_center(&center);
		m_world_f_object.inline_vmult4(&center, &center_ws);
	}
	else
	{
		center_ws.set(m_world_f_object.get_position());
	}
	return to_vector(center_ws);
}

// An attached part is detached with the parameters and the objects below it
// are attached to it again (their collision states kept); a part with a
// golem controller loses it.
void PhySys::Detach(CObject* object, const DetachParms& parms)
{
	if (object->animTechnique == CObject::ANIM_ATTACHED)
	{
		CollisionStates states;
		DetachChildrenR(object->index, object, states);
		DetachOne(object, parms);
		AttachChildren(object, object);
		RestoreCollisionStates(states);
	}
	else if (object->animTechnique == CObject::ANIM_GOLEM)
	{
		delete object->controller;
		object->controller = nullptr;
	}

	object->animTechnique = CObject::ANIM_OWN_OBJECT;
}

void PhySys::AttachChildren(CObject* root, CObject* object)
{
	AttachChildrenR(object->index, root, object);
}

// The object and the objects below it are attached to the root's IVP
// object; the collision states of those below are kept.
void PhySys::Attach(CObject* root, CObject* object)
{
	CollisionStates states;
	DetachChildrenR(object->index, object, states);
	AttachOne(root, object);
	AttachChildren(root, object);
	RestoreCollisionStates(states);
}

const char* PhySys::GetCollisionGroup(const CObject* object)
{
	return object->physical->nocoll_group_ident;
}

void PhySys::SetCollisionGroup(CObject* object, const char* const group)
{
	safe_strcpy(object->physical->nocoll_group_ident, IVP_NO_COLL_GROUP_STRING_LEN, group);
	object->physical->recheck_collision_filter();
}

// The object goes to the new place, and the objects below it with it.
void PhySys::BeamR(CObject* object, const Vector& position, const Matrix& orientation, bool optimize)
{
	const Transform transform(orientation, position);
	const Transform inverse = object->get_transform().get_inverse();

	BeamOne(object, transform, optimize);
	BeamChildrenR(object, object->get_index(), transform, inverse, optimize);
}

// The controller, the collision manager, the IVP object and the surface
// manager go.
void PhySys::DeactivatePhysics(CObject* object)
{
	delete object->controller;
	object->controller = nullptr;
	delete object->collisionStateManager;
	object->collisionStateManager = nullptr;

	if (IVP_Real_Object* physical = object->physical)
	{
		object->physical = nullptr;
		object->system = 0;
		physical->delete_silently();
	}

	delete reinterpret_cast<IVP_SurfaceManager*>(object->multipart);
	object->multipart = 0;
}

void PhySys::DeactivatePhysicsR(CObject* object)
{
	DeactivatePhysics(object);
	DeactivateChildrenR(object, object->index);
}

// The core's damping: linear, and per axis for the rotation.
void PhySys::GetDamping(const CObject* object, float& linear, Vector& angular)
{
	const IVP_Core* core = object->physical->get_core();

	linear = core->speed_damp_factor;
	angular = to_vector(core->rot_speed_damp_factor);
}

void PhySys::SetDamping(CObject* object, float linear, const Vector& angular)
{
	IVP_Core* core = object->physical->get_core();

	core->speed_damp_factor = linear;
	core->rot_speed_damp_factor = to_ivp_float(angular);
}

void PhySys::Wakeup(CObject* object)
{
	object->physical->ensure_in_simulation();
}

void PhySys::AddImpulseAtPoint(CObject* object, const Vector& impulse, const Vector& point)
{
	IVP_U_Float_Point impulse_ws = to_ivp_float(impulse);
	IVP_U_Point point_ws;
	to_ivp(point_ws, point);
	object->physical->async_push_object_ws(&point_ws, &impulse_ws);
}

void PhySys::LinearImpulse(CObject* object, const Vector& impulse, float factor)
{
	const IVP_U_Float_Point p = to_ivp_float(impulse);
	object->physical->get_core()->async_center_push_core_multiple_ws(&p, factor);
}

void PhySys::AngularImpulse(CObject* object, const Vector& impulse, float factor)
{
	const IVP_U_Float_Point p = to_ivp_float(impulse);
	object->physical->get_core()->async_rot_push_core_multiple_ws(&p, factor);
}

// In the object's own frame.
void PhySys::AngularImpulseOS(CObject* object, const Vector& impulse, float factor)
{
	const IVP_U_Float_Point p = to_ivp_float(impulse);
	object->physical->get_core()->async_rot_push_core_multiple_cs(&p, factor);
}

void PhySys::AddToVelocity(CObject* object, const Vector& velocity)
{
	const IVP_U_Float_Point p = to_ivp_float(velocity);
	object->physical->async_add_speed_object_ws(&p);
}

// In the object's own frame.
void PhySys::AddToAngularVelocityOS(CObject* object, const Vector& velocity)
{
	const IVP_U_Float_Point p = to_ivp_float(velocity);
	object->physical->async_add_rot_speed_object_cs(&p);
}

// The core's rotation speed, in its own frame.
Vector PhySys::GetAngularVelocityOS(const CObject* object)
{
	return to_vector(object->physical->get_core()->rot_speed);
}

// Outside single player a remote-controlled object answers the velocity its
// controller tracks; otherwise the core's speed, zero outside the physics
// simulation.
Vector PhySys::GetVelocity(const CObject* object)
{
	if (!SinglePlayer() && object->controller)
	{
		if (const CRemotePhysicsController* remote = dynamic_cast<const CRemotePhysicsController*>(object->controller))
		{
			return remote->predictedVelocity;
		}
	}

	return object->physical ? to_vector(object->physical->get_core()->speed) : Vector(0.0f, 0.0f, 0.0f);
}

// What the collision manager wants; false outside the physics simulation.
bool PhySys::GetCollisionState(const CObject* object)
{
	if (object->physical)
	{
		return object->collisionStateManager->get_desired_collision_state();
	}
	return false;
}

void PhySys::SetCollisionState(CObject* object, bool enable)
{
	if (object->physical)
	{
		object->collisionStateManager->enable_collisions(enable, true);
	}
}

// From here on the object follows the remote updates: a golem controller
// that is also the remote simulation. The angular velocity is not used.
void PhySys::RCBegin(CSimple* simple, const Vector& position, const Vector& velocity, const Quaternion& orientation, const Vector&)
{
	IVP_Template_Controller_Golem templ;

	templ.force_factor = 1.0f;
	templ.damp_factor = 1.0f;
	templ.torque_factor = 1.0f;
	templ.angular_damp_factor = 1.0f;
	templ.max_translation_force.set(1e12f, 1e12f, 1e12f);
	templ.max_torque = 1e12f;
	templ.max_delta_position = RC_MAX_DELTA_POSITION;
	templ.max_delta_orientation = RC_MAX_DELTA_ORIENTATION;
	simple->controller = new CRemotePhysicsController(simple->physical, &templ, position, velocity, orientation);
}

// A remote update for the controller RCBegin made.
void PhySys::RCSet(CSimple* simple, const Vector& position, const Quaternion& orientation, double time)
{
	if (simple->controller)
	{
		static_cast<CRemotePhysicsController*>(simple->controller)->RemoteUpdate(position, orientation, time);
	}
}

void PhySys::RCEnd(CSimple* simple)
{
	if (simple->controller)
	{
		delete simple->controller;
		simple->controller = nullptr;
	}
}

PhySys::Controller::Controller()
{
}

// Out of the environment while it controls cores.
PhySys::Controller::~Controller()
{
	UnRegister(this);
}

void PhySys::Controller::core_is_going_to_be_deleted_event(IVP_Core*)
{
	UnRegister(this);
}

IVP_U_Vector<IVP_Core>* PhySys::Controller::get_associated_controlled_cores()
{
	return &cores;
}

IVP_CONTROLLER_PRIORITY PhySys::Controller::get_controller_priority()
{
	return IVP_CP_ACTUATOR;
}

void PhySys::Controller::wakeup()
{
	if (cores.len() != 0)
	{
		cores.element_at(0)->environment->get_controller_manager()->ensure_controller_in_simulation(this);
	}
}

// The object's core is added, the controller announced and put in the
// simulation.
void PhySys::Controller::Register(Controller* controller, CObject* object)
{
	IVP_Core* core = object->physical->get_core();

	controller->cores.add(core);
	core->environment->get_controller_manager()->announce_controller_to_environment(controller);
	core->environment->get_controller_manager()->ensure_controller_in_simulation(controller);
}

void PhySys::Controller::UnRegister(Controller* controller)
{
	if (controller->cores.len() > 0)
	{
		IVP_Controller_Manager::remove_controller_from_environment(controller, IVP_TRUE);
		controller->cores.clear();
	}
}

// The first core.
void PhySys::Controller::push(const Vector& force, float time)
{
	const IVP_U_Float_Point p = to_ivp_float(force);
	cores.element_at(0)->async_center_push_core_multiple_ws(&p, time);
}

void PhySys::Controller::rotate(const Vector& torque, float time)
{
	const IVP_U_Float_Point p = to_ivp_float(torque);
	cores.element_at(0)->async_rot_push_core_multiple_ws(&p, time);
}

PhySys::PhyPerfCounter::PhyPerfCounter() : unknown04(0), unknown08(false)
{
}

void PhySys::PhyPerfCounter::start_pcount()
{
}

void PhySys::PhyPerfCounter::pcount(IVP_PERFORMANCE_ELEMENT)
{
}

void PhySys::PhyPerfCounter::stop_pcount()
{
}

// The counter goes with its environment.
void PhySys::PhyPerfCounter::environment_is_going_to_be_deleted(IVP_Environment*)
{
	delete this;
}

void PhySys::PhyPerfCounter::reset_and_print_performance_counters(IVP_Time)
{
}
