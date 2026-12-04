#include <float.h>
#include <math.h>
#include <string.h>

#include <algorithm>
#include <map>
#include <set>
#include <vector>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/JointInfo.h>

#include "Archetype.h"
#include "CBeam.h"
#include "CObject.h"
#include "CProjectile.h"
#include "CSimple.h"
#include "Common.h"
#include "CommonInternal.h"
#include "IObjDB.h"
#include "PhyArch.h"
#include "PhySys.h"
#include "PhySysIVP.h"
#include "PhySysInternal.h"
#include "Universe.h"

#include <shortestdistanceutil.h>		// (needs the IVP headers of PhySysIVP.h)

/*
 * physys.cpp
 *
 * The physics of the star systems: each system has an IVP environment
 * (made by its first Startup, deleted by its last Shutdown) that steps with
 * the game (Update). Game objects are made physical here (BuildIVP_Real from
 * the .sur parts of their engine instances, BuildIVP_Sphere as a ball), lose
 * their physics again, and their loose parts become objects of their own.
 * Phantoms, the ray and sphere queries and the collisions of the last step
 * are here too.
 *
 * PhyObj.cpp has the functions of one object's physics (mass, velocity,
 * impulses, attaching, beaming), PhyCollisionStateManager.cpp the collision
 * state of an object.
 */

namespace
{
	// The longest step of the simulation, and in multiplayer the least time
	// that is stepped at once.
	const double MAX_TIME_STEP = 0.0999;
	const double MIN_TIME_STEP = 0.0051;
}

// The physics of one star system: its IVP environment, the collisions of its
// last step (event_post_collision adds them, update empties the list first)
// and the objects that move (revived ones are added, frozen and deleted ones
// removed). It listens to its environment's objects and collisions and is its
// collision filter.
struct PhysicalSystem : public IVP_Listener_Object, public IVP_Listener_Collision, public IVP_Collision_Filter_Coll_Group_Ident
{
	PhysicalSystem(unsigned int system);

	// IVP_Listener_Object
	void event_object_deleted(IVP_Event_Object* event) override;
	void event_object_created(IVP_Event_Object* event) override;
	void event_object_revived(IVP_Event_Object* event) override;
	void event_object_frozen(IVP_Event_Object* event) override;

	// IVP_Listener_Collision
	void event_post_collision(IVP_Event_Collision* event) override;

	// IVP_Collision_Filter
	IVP_BOOL check_objects_for_collision_detection(IVP_Real_Object* object0, IVP_Real_Object* object1) override;
	void environment_will_be_deleted(IVP_Environment* environment) override;

	void create_polygon(CObject* object, IVP_Template_Real_Object* templ);
	IVP_Real_Object* create_ball(const Vector& position, const Matrix& orientation, float radius, IVP_Template_Real_Object* templ);
	void startup();
	void update(float delta);
	void generate_collisions(CBeam* beam, const Vector& direction, float length);
	int find_ray_collisions(const Vector& from, const Vector& to, PhySys::RayHit* hits, int max_hits);
	int find_sphere_collisions(const Vector& center, float radius, CObject** objects, int max_objects);

	unsigned int system;
	IVP_Environment* environment;
	std::vector<PhySys::CollisionEvent> collisions;		// the last step's (PhySys::GetCollisions)
	std::set<CObject*> moving;							// (PhySys::MovingObjectCount)
	int refCount;										// the Startup calls not shut down yet
	double unstepped;									// the time not stepped yet (multiplayer)
};

namespace
{
	// The systems by id.
	std::map<unsigned int, PhysicalSystem> systems;

	// An IVP golem controller that beams its object to the target when it
	// cannot reach it: the controller of a part that follows its object
	// (CreateParms::animTechnique 1).
	class FLControllerGolem : public IVP_Controller_Golem
	{
	public:
		FLControllerGolem(IVP_Real_Object* object, const IVP_Template_Controller_Golem* templ) : IVP_Controller_Golem(object, templ)
		{
		}

		IVP_RETURN_TYPE resolve_for_problem(IVP_Event_Sim* event_sim, IVP_GOLEM_PROBLEM problem) override;
	};

	IVP_RETURN_TYPE FLControllerGolem::resolve_for_problem(IVP_Event_Sim* event_sim, IVP_GOLEM_PROBLEM)
	{
		beam_object_to_target_position(event_sim);
		return IVP_FAULT;
	}

	// A synapse of a mindist (IVP's own get_synapse is IVP_Mindist's).
	IVP_Synapse_Real* get_synapse(IVP_Mindist_Base* mindist, int i)
	{
		return static_cast<IVP_Synapse_Real*>(mindist->get_mindist_synapse(i));
	}
}

IVP_Material* PhySys::material = nullptr;

IVP_BOOL (*PhySys::m_pCollisionFilter)(IVP_Real_Object* a, IVP_Real_Object* b) = nullptr;

namespace PhySys
{
	// A phantom of CreatePhantom (the handle the phantom functions take):
	// the IVP phantom object, the surface made for it and its surface
	// manager, the object told about the objects that enter and leave (it
	// listens to the phantom's set of intruding objects), the object it is
	// attached to and the system.
	struct Phantom final : public IVP_Listener_Set_Active<IVP_Real_Object>
	{
		Phantom() : object(nullptr), surface(nullptr), surfaceManager(nullptr), callback(nullptr), attached(nullptr), system(0)
		{
		}

		~Phantom()
		{
			if (object)
			{
				object->delete_silently();
			}
			if (surface)
			{
				ivp_free_aligned(surface);
			}
			delete surfaceManager;
		}

		void element_added(IVP_U_Set_Active<IVP_Real_Object>* set, IVP_Real_Object* elem) override;
		void element_removed(IVP_U_Set_Active<IVP_Real_Object>* set, IVP_Real_Object* elem) override;
		void pset_is_going_to_be_deleted(IVP_U_Set_Active<IVP_Real_Object>* set) override;

		IVP_Real_Object* object;			// the IVP phantom
		IVP_Compact_Surface* surface;		// the surface made for it (a box phantom's)
		IVP_SurfaceManager* surfaceManager;
		CObjectCB* callback;				// PhantomParms::callback
		CObject* attached;					// AttachPhantom's object
		unsigned int system;
	};
}

namespace
{
	// What an engine instance's joint makes of its transform, which starts
	// as its parent's.
	void ApplyJoint(Transform& transform, INSTANCE_INDEX child)
	{
		const JointInfo* info = DALib::Engine->get_joint_info(child);
		const Matrix orientation = transform;
		Matrix& rotation = transform;

		switch (info->type)
		{
		case JT_REVOLUTE:
		{
			float angle;
			DALib::Engine->get_joint_state(child, IE_JST_BASIC, &angle);

			// The rotation by the angle about the axis.
			const float half_angle = angle * 0.5f;
			const float sine = static_cast<float>(sin(half_angle)) / info->axis.magnitude();
			Quaternion q;
			q.s = static_cast<float>(cos(half_angle));
			q.v = info->axis * sine;

			rotation *= Matrix(q) * info->rel_orientation;
			transform.translation += orientation * info->parent_point - rotation * info->child_point;
			break;
		}

		case JT_FIXED:
			rotation *= info->rel_orientation;
			transform.translation += orientation * info->child_point;
			break;

		case JT_PRISMATIC:
		{
			float offset;
			DALib::Engine->get_joint_state(child, IE_JST_BASIC, &offset);
			rotation *= info->rel_orientation;
			transform.translation += orientation * (info->parent_point + info->axis * offset) - rotation * info->child_point;
			break;
		}

		default:
			break;
		}
	}

	// Lists the part and its engine instance in the object's parts.
	void AddPart(CObject* object, unsigned int id, INSTANCE_INDEX instance)
	{
		const CObject::PartInstance part = { id, instance, false };
		object->parts.push_back(part);
	}

	// The template of a real object with the parameters' collision group,
	// mass, damping and (when they give one) moment of inertia.
	void SetupTemplate(IVP_Template_Real_Object& templ, const PhySys::CreateParms& parms)
	{
		templ.set_nocoll_group_ident(parms.collisionGroup);
		templ.mass = parms.mass;
		templ.speed_damp_factor = parms.linearDamping;
		templ.rot_speed_damp_factor = IVP_U_Point(parms.angularDamping.x, parms.angularDamping.y, parms.angularDamping.z);
	}

	void SetupInertia(IVP_Template_Real_Object& templ, const PhySys::CreateParms& parms)
	{
		if (parms.hasInertia)
		{
			templ.rot_inertia_is_factor = IVP_FALSE;
			IVP_U_Float_Point inertia;
			inertia.set(parms.momentOfInertia.x, parms.momentOfInertia.y, parms.momentOfInertia.z);
			templ.rot_inertia = inertia;
			templ.auto_check_rot_inertia = 0.0f;
		}
	}

	// The IVP object of a part of the object (its surface, the parameters):
	// the part's surface manager, the collision state manager, the IVP
	// polygon. Multiplayer objects get the identity as their mass centre.
	void BuildPartIVP_Real(CObject* object, const PhyArch::Part* part, const PhySys::CreateParms& parms)
	{
		if (!part->surface)
		{
			COMMON_ERROR("%s", "BuildPartIVP_Real(): No surface input for part_arch");
			return;
		}

		object->surfaceExtents = part;
		object->multipart = reinterpret_cast<intptr_t>(new PhySys::PhySurfaceManager(part->surface, object));
		object->collisionStateManager = new PhySys::PhyCollisionStateManager(object);

		IVP_Template_Real_Object templ;
		SetupTemplate(templ, parms);
		templ.physical_unmoveable = static_cast<IVP_BOOL>(parms.unmoveable);

		// The template points at the mass centre until the polygon is made.
		// (The shipped code keeps the matrix in the inner block, which ends
		// before the polygon is made; it lives as long as the template here.)
		IVP_U_Matrix mass_center;
		if (!SinglePlayer())
		{
			mass_center.init();
			templ.mass_center_override = &mass_center;
		}

		SetupInertia(templ, parms);

		const auto it = systems.find(parms.system);
		if (it != systems.end())
		{
			it->second.create_polygon(object, &templ);
		}
		else
		{
			COMMON_ERROR("%s", "Tried to create physics before Ipion was initialized.");
		}
	}

	// The controller of a part that is an object of its own: a golem that
	// keeps it where its parent object says (animTechnique 1), or the part
	// attached to its root's IVP object (2).
	void SetupPartController(CObject* object, const PhySys::CreateParms& parms)
	{
		switch (parms.animTechnique)
		{
		case 1:
		{
			object->animTechnique = CObject::ANIM_GOLEM;
			IVP_Template_Controller_Golem templ;
			templ.force_factor = PhySys::GOLEM_FORCE_FACTOR;
			templ.damp_factor = PhySys::GOLEM_DAMP_FACTOR;
			templ.torque_factor = PhySys::GOLEM_TORQUE_FACTOR;
			templ.angular_damp_factor = PhySys::GOLEM_ANGULAR_DAMP_FACTOR;
			templ.max_translation_force.set(PhySys::GOLEM_MAX_TRANSLATION_FORCE.x, PhySys::GOLEM_MAX_TRANSLATION_FORCE.y,
				PhySys::GOLEM_MAX_TRANSLATION_FORCE.z);
			templ.max_torque = PhySys::GOLEM_MAX_TORQUE;
			templ.max_delta_position = PhySys::GOLEM_MAX_DELTA_POSITION;
			templ.max_delta_orientation = PhySys::GOLEM_DELTA_ORIENTATION;
			FLControllerGolem* golem = new FLControllerGolem(object->physical, &templ);
			object->controller = golem;

			const IVP_Time now = (PhySys::GetCurrentTime)(parms.system);
			IVP_U_Point position;
			to_ivp(position, object->get_position());
			const IVP_U_Quat orientation = to_ivp(Quaternion(object->get_orientation()));
			IVP_U_Float_Point velocity;
			velocity.set(0.0f, 0.0f, 0.0f);
			golem->set_prime_position(&position, &velocity, now);
			golem->set_prime_orientation(&orientation, now);
			break;
		}

		case 2:
			object->animTechnique = CObject::ANIM_ATTACHED;
			IVP_Object_Attach::attach_object(GetRoot(object)->physical, object->physical, -1.0f);
			break;
		}
	}

	// The engine instance below the object: a loose part (one whose .sur
	// part is not fixed) becomes an object of its own, with its own IVP
	// object and controller; any other part becomes a part of the object.
	// Then its children, down the hierarchy.
	void BuildChildIVP_Real(CObject* object, INSTANCE_INDEX instance, const PhySys::CreateParms& parms)
	{
		const PartName name = DALib::Engine->get_instance_part_name(instance);
		const unsigned int id = name.crc;
		const PhyArch::Part* part = object->get_archetype()->get_phy_part(id);
		CObject* owner;

		if (part && !part->fixed)
		{
			owner = CObject::Alloc(CObject::COBJECT_MASK);
			owner->open(object->get_archetype());
			DALib::Engine->set_instance_handler(instance, owner);
			DALib::Engine->set_user_data(instance, reinterpret_cast<intptr_t>(owner));
			AddPart(owner, id, instance);
			BuildPartIVP_Real(owner, part, parms);
			SetupPartController(owner, parms);
		}
		else
		{
			DALib::Engine->set_user_data(instance, reinterpret_cast<intptr_t>(object));
			AddPart(object, id, instance);
			owner = object;
		}

		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
		{
			BuildChildIVP_Real(owner, child, parms);
		}
	}

	// The engine instance (below the parent) becomes an object of its own
	// with the parameters: its own IVP object, the instances below it that
	// were the parent's parts are its parts, its velocity is the parent's.
	CObject* MakeDetachedPart(CObject* parent, INSTANCE_INDEX instance, const PhySys::DetachParms& parms)
	{
		CObject* object = CObject::Alloc(CObject::COBJECT_MASK);
		DALib::Engine->set_instance_handler(instance, object);
		object->open(parent->get_archetype());
		const PartName name = DALib::Engine->get_instance_part_name(instance);
		const PhyArch::Part* part = parent->get_archetype()->get_phy_part(name.crc);
		if (!part)
		{
			part = PhyArch::GetDefaultPart();
		}
		object->surfaceExtents = part;
		object->multipart = reinterpret_cast<intptr_t>(new PhySys::PhySurfaceManager(part->surface, object));
		object->collisionStateManager = new PhySys::PhyCollisionStateManager(object);

		IVP_Template_Real_Object templ;
		templ.physical_unmoveable = IVP_FALSE;
		templ.mass = parms.mass;
		templ.speed_damp_factor = parms.linearDamping;
		templ.rot_speed_damp_factor = IVP_U_Point(parms.angularDamping.x, parms.angularDamping.y, parms.angularDamping.z);
		templ.set_nocoll_group_ident(parms.collisionGroup);
		if (parms.hasInertia)
		{
			templ.rot_inertia_is_factor = IVP_FALSE;
			templ.rot_inertia.set(parms.inertia.x, parms.inertia.y, parms.inertia.z);
			templ.auto_check_rot_inertia = 0.0f;
		}

		systems.find(parent->system)->second.create_polygon(object, &templ);
		DALib::Engine->set_user_data(instance, reinterpret_cast<intptr_t>(object));

		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, 0, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, 0, child))
		{
			if (reinterpret_cast<CObject*>(DALib::Engine->get_user_data(child)) == parent)
			{
				DALib::Engine->set_user_data(child, reinterpret_cast<intptr_t>(object));
			}
		}

		for (auto it = parent->parts.begin(); it != parent->parts.end(); )
		{
			if (IsDescendant(instance, it->inst))
			{
				object->parts.push_back(*it);
				it = parent->parts.erase(it);
			}
			else
			{
				++it;
			}
		}

		PhySys::AttachChildren(object, object);
		if (PhySys::GetCollisionState(parent) && object->physical)
		{
			object->collisionStateManager->enable_collisions(true, true);
		}
		PhySys::AddToVelocity(object, PhySys::GetVelocity(parent));
		return object;
	}

	void ReMakeChildR(CObject* owner, INSTANCE_INDEX instance, const PhySys::CreateParms& parms);

	// A new IVP object for the object (a polygon with its surface manager,
	// else a ball of the radius), and for the objects below it.
	void ReMakePhysical(CObject* object, const PhySys::CreateParms& parms, float radius)
	{
		IVP_Template_Real_Object templ;
		SetupTemplate(templ, parms);
		templ.physical_unmoveable = IVP_FALSE;
		SetupInertia(templ, parms);

		PhysicalSystem& system = systems.find(parms.system)->second;
		if (object->multipart != 0)
		{
			system.create_polygon(object, &templ);
		}
		else
		{
			object->physical = system.create_ball(object->get_position(), object->get_orientation(), radius, &templ);
			object->system = system.system;
			object->physical->client_data = object;
		}

		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(object->get_index(), EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(object->get_index(), EN_DONT_RECURSE, child))
		{
			ReMakeChildR(object, child, parms);
		}
	}

	// The engine instance below the owner: an object of its own is made
	// physical again and attached to the root's object, a part's instances
	// are looked at in turn.
	void ReMakeChildR(CObject* owner, INSTANCE_INDEX instance, const PhySys::CreateParms& parms)
	{
		CObject* object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(instance));
		if (object && object != owner)
		{
			ReMakePhysical(object, parms, 0.0f);
			CObject* root = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(GetRoot(owner->get_index())));
			PhySys::Attach(root, object);
			if (parms.collisionState)
			{
				object->collisionStateManager->enable_collisions(true, true);
			}
		}
		else
		{
			for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
				child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
			{
				ReMakeChildR(owner, child, parms);
			}
		}
	}

	void UnMakeObjectR(CObject* object);

	// The engine instance below the owner: an object of its own loses its
	// IVP object (and the objects below it), a part's instances are looked
	// at in turn.
	void UnMakeChildR(CObject* owner, INSTANCE_INDEX instance)
	{
		CObject* object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(instance));
		if (object && object != owner)
		{
			UnMakeObjectR(object);
		}
		else
		{
			for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
				child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
			{
				UnMakeChildR(owner, child);
			}
		}
	}

	// The object loses its IVP object, and so do the objects below it.
	void UnMakeObjectR(CObject* object)
	{
		IVP_Real_Object* physical = object->physical;
		object->physical = nullptr;
		object->system = 0;
		physical->delete_silently();

		if (object->index != INVALID_INSTANCE_INDEX)
		{
			for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(object->index, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
				child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(object->index, EN_DONT_RECURSE, child))
			{
				UnMakeChildR(object, child);
			}
		}
	}

	// The hits of the ray on the object, nearest first (at most max_hits).
	int FindRayIntersect(CObject* object, const IVP_Ray_Solver_Template* templ, PhySys::RayHit* hits, int max_hits)
	{
		int count = 0;
		IVP_Ray_Solver_Min_Hash solver(templ);
		solver.check_ray_against_object(object->physical);

		const Vector start = to_vector(templ->ray_start_point);
		const Vector direction = to_vector(templ->ray_normized_direction);
		IVP_U_Min_Hash* result = solver.get_result_min_hash();
		IVP_Ray_Hit* hit;
		while ((hit = static_cast<IVP_Ray_Hit*>(result->find_min_elem())) != nullptr && count < max_hits)
		{
			CObject* hit_object = static_cast<CObject*>(hit->hit_real_object->client_data);
			if (hit_object)
			{
				hits[count].object = hit_object;
				hits[count].position = start + direction * hit->hit_distance;
				hits[count].part = hit->hit_compact_ledge ? hit->hit_compact_ledge->get_client_data() : 0;
				count++;
			}
			result->remove(hit);
		}
		return count;
	}

	// The IVP polygon of a phantom at the position and orientation in the
	// system.
	IVP_Polygon* CreatePhantomPolygon(PhysicalSystem& system, IVP_SurfaceManager* surface_manager, IVP_Template_Real_Object* templ,
		const Vector& position, const Matrix& orientation)
	{
		IVP_U_Point p;
		to_ivp(p, position);
		const IVP_U_Quat o = to_ivp(Quaternion(orientation));
		if (!templ->material)
		{
			templ->material = PhySys::material;
		}
		return system.environment->create_polygon(surface_manager, templ, &o, &p);
	}

	// Makes the IVP object of a new phantom a phantom that manages its
	// intruding objects, and has the callback of the parameters told about
	// them.
	void ConvertToPhantom(PhySys::Phantom* phantom, const PhySys::PhantomParms& parms)
	{
		IVP_Template_Phantom templ;
		templ.manage_intruding_objects = IVP_TRUE;
		templ.full_collision = static_cast<IVP_BOOL>(parms.fullCollision);
		phantom->object->convert_to_phantom(&templ);
		if (parms.callback)
		{
			phantom->callback = parms.callback;
			phantom->object->get_controller_phantom()->get_intruding_objects()->add_listener_set_active(phantom);
		}
	}

	// The point of the synapse's object - its corner, edge, triangle or ball
	// - nearest to the point.
	void CalcClosestPointOnSynapse(const IVP_U_Point* point, IVP_Synapse_Real* synapse, IVP_U_Point* closest)
	{
		IVP_Cache_Object* cache = synapse->get_object()->get_cache_object();

		switch (synapse->get_status())
		{
		case IVP_ST_POINT:
			cache->transform_position_to_world_coords(synapse->get_edge()->get_start_point(synapse->get_ledge()), closest);
			break;

		case IVP_ST_EDGE:
		{
			const IVP_Compact_Edge* edge = synapse->get_edge();
			IVP_U_Point w0, w1;
			cache->transform_position_to_world_coords(edge->get_start_point(synapse->get_ledge()), &w0);
			cache->transform_position_to_world_coords(edge->get_opposite()->get_start_point(synapse->get_ledge()), &w1);
			ShortestDistanceUtil::PointToEdge(point, &w0, &w1, closest);
			break;
		}

		case IVP_ST_TRIANGLE:
		{
			const IVP_Compact_Ledge* ledge = synapse->get_ledge();
			const IVP_Compact_Triangle* triangle = synapse->get_edge()->get_triangle();
			IVP_U_Point w0, w1, w2;
			cache->transform_position_to_world_coords(triangle->get_edge(0)->get_start_point(ledge), &w0);
			cache->transform_position_to_world_coords(triangle->get_edge(1)->get_start_point(ledge), &w1);
			cache->transform_position_to_world_coords(triangle->get_edge(2)->get_start_point(ledge), &w2);
			ShortestDistanceUtil::PointToTriangle(point, &w0, &w1, &w2, closest);
			break;
		}

		case IVP_ST_BALL:
		{
			IVP_Real_Object* ball = synapse->get_object();
			closest->set(&ball->get_core()->get_m_world_f_core_PSI()->vv);
			IVP_U_Float_Point direction;
			direction.subtract(closest, point);
			direction.normize();
			closest->add_multiple(closest, &direction, -ball->get_geom_radius());
			break;
		}

		default:
			COMMON_ERROR("PhySys::CalcClosestPointOnSynapse(): Unknown IVP_Synapse type (%d).", synapse->get_status());
			closest->set_to_zero();
			break;
		}
		cache->remove_reference();
	}

	// The object (with its engine instance, the instances of its joints and
	// its bounds) where its IVP object is.
	void UpdateObject(CObject* object)
	{
		IVP_U_Quat rotation;
		IVP_U_Point position;
		object->physical->get_quat_world_f_object_AT(&rotation, &position);
		object->set_position(to_vector(position));
		object->set_orientation(Matrix(Quaternion(rotation.w, rotation.x, rotation.y, rotation.z)));
		if (object->index != INVALID_INSTANCE_INDEX)
		{
			float radius;
			Vector center;
			DALib::Engine->get_instance_bounding_sphere(object->index, EN_DONT_RECURSE, &radius, &center);
			DALib::Engine->set_instance_bounding_sphere(object->index, EN_DONT_RECURSE, radius, center);
			PhySys::UpdateJointsR(object->index, object);
		}
		if (CSimple* simple = CSimple::cast(object))
		{
			simple->cache_physical_props();
		}
	}
}

void PhySys::UpdateJointsR(INSTANCE_INDEX parent, CObject* owner)
{
	if (parent == INVALID_INSTANCE_INDEX)
	{
		return;
	}

	const Transform& parent_transform = DALib::Engine->get_transform(parent);

	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(parent, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
		child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(parent, EN_DONT_RECURSE, child))
	{
		if (reinterpret_cast<CObject*>(DALib::Engine->get_user_data(child)) == owner)
		{
			Transform transform = parent_transform;
			ApplyJoint(transform, child);
			DALib::Engine->set_transform(child, transform);
			float radius;
			Vector center;
			DALib::Engine->get_instance_bounding_sphere(child, EN_DONT_RECURSE, &radius, &center);
			DALib::Engine->set_instance_bounding_sphere(child, EN_DONT_RECURSE, radius, center);
			UpdateJointsR(child, owner);
		}
	}
}

bool PhySys::AnyActive()
{
	return !systems.empty();
}

// Makes the object physical with the .sur part of its instance (the default
// part without one), and the instances below it - with a golem child's
// parameters (animTechnique 1) or the defaults (2).
void PhySys::BuildIVP_Real(CObject* object, const CreateParms& parms)
{
	const INSTANCE_INDEX instance = object->index;
	DALib::Engine->set_user_data(instance, reinterpret_cast<intptr_t>(object));
	const PartName name = DALib::Engine->get_instance_part_name(instance);
	const unsigned int id = name.crc;
	AddPart(object, id, instance);

	const PhyArch::Part* part = object->get_archetype()->get_phy_part(id);
	if (!part)
	{
		part = PhyArch::GetDefaultPart();
	}
	BuildPartIVP_Real(object, part, parms);

	if (!object->physical)
	{
		COMMON_ERROR("BuildIVP_Real(): failed to create ivp_real for part (%s) in file (%s).", name.name ? name.name : "",
			object->get_archetype()->archName.get_string());
		return;
	}

	CreateParms child_parms = parms;
	child_parms.unmoveable = false;
	if (parms.animTechnique == 1)
	{
		child_parms.mass = GOLEM_CHILD_MASS;
		child_parms.linearDamping = GOLEM_CHILD_LINEAR_DAMP;
		child_parms.angularDamping = GOLEM_CHILD_ANGULAR_DAMP;
	}
	else if (parms.animTechnique == 2)
	{
		child_parms.mass = 1.0f;
		child_parms.linearDamping = DEFAULT_LINEAR_DAMPING;
		child_parms.angularDamping = DEFAULT_ANGULAR_DAMPING;
	}

	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
		child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
	{
		BuildChildIVP_Real(object, child, child_parms);
	}

	if (parms.collisionState)
	{
		object->enable_collisions_r(true);
	}
}

// Makes the object physical as a ball of the radius.
void PhySys::BuildIVP_Sphere(CObject* object, float radius, const CreateParms& parms)
{
	IVP_Template_Real_Object templ;
	SetupTemplate(templ, parms);
	templ.physical_unmoveable = static_cast<IVP_BOOL>(parms.unmoveable);

	PhysicalSystem& system = systems.find(parms.system)->second;
	object->physical = system.create_ball(object->get_position(), object->get_orientation(), radius, &templ);
	object->system = system.system;
	object->physical->client_data = object;

	if (parms.collisionState && object->physical)
	{
		object->collisionStateManager = new PhyCollisionStateManager(object);
		object->collisionStateManager->enable_collisions(true, true);
	}

	DALib::Engine->set_user_data(object->get_index(), reinterpret_cast<intptr_t>(object));
}

// The material is made by the first call, a system's physics by the first
// call for it.
void PhySys::Startup(unsigned int system)
{
	if (!material)
	{
		material = new IVP_Material_Simple(static_cast<IVP_DOUBLE>(MATERIAL_FRICTION), static_cast<IVP_DOUBLE>(MATERIAL_ELASTICITY));
	}

	systems.try_emplace(system, system).first->second.startup();
}

// A system's physics go with its last Shutdown; the material and qhull's
// memory with the last system.
void PhySys::Shutdown(unsigned int system)
{
	const auto it = systems.find(system);
	if (it != systems.end())
	{
		PhysicalSystem& ps = it->second;
		if (--ps.refCount == 0)
		{
			delete ps.environment;
			ps.environment = nullptr;
		}
		if (ps.refCount == 0)
		{
			systems.erase(it);
		}
	}

	if (systems.empty())
	{
		delete material;
		material = nullptr;
		IVP_SurfaceBuilder_Pointsoup::cleanup();
	}
}

void PhySys::Update(unsigned int system, float delta)
{
	systems.find(system)->second.update(delta);
}

void PhySys::GetCollisions(unsigned int system, const CollisionEvent*& begin, const CollisionEvent*& end)
{
	const PhysicalSystem& ps = systems.find(system)->second;
	begin = ps.collisions.data();
	end = ps.collisions.data() + ps.collisions.size();
}

IVP_Time (PhySys::GetCurrentTime)(unsigned int system)
{
	return systems.find(system)->second.environment->get_current_time();
}

unsigned int PhySys::MovingObjectCount(unsigned int system)
{
	return static_cast<unsigned int>(systems.find(system)->second.moving.size());
}

// The beam's collisions along its last move.
void PhySys::GenerateCollisions(CBeam* beam)
{
	Vector direction = beam->get_position() - beam->get_last_pos();
	const float length = direction.magnitude();
	if (length > 0.0001)
	{
		PhysicalSystem& ps = systems.find(beam->get_object_database()->get_system()->get_id())->second;
		direction *= 1.0f / length;
		ps.generate_collisions(beam, direction, length);
	}
}

int PhySys::FindRayCollisions(unsigned int system, const Vector& from, const Vector& to, RayHit* hits, int max_hits)
{
	const auto it = systems.find(system);
	if (it == systems.end())
	{
		return 0;
	}
	return it->second.find_ray_collisions(from, to, hits, max_hits);
}

int PhySys::FindRayIntersect(CObject* object, const Vector& from, const Vector& to, RayHit* hits, int max_hits)
{
	IVP_Ray_Solver_Template templ;
	templ.ray_flags = IVP_RAY_SOLVER_ALL;
	Vector direction = to - from;
	const float length = direction.magnitude();
	direction *= 1.0f / length;
	templ.ray_length = length;
	to_ivp(templ.ray_start_point, from);
	templ.ray_normized_direction.set(direction.x, direction.y, direction.z);
	return ::FindRayIntersect(object, &templ, hits, max_hits);
}

int PhySys::FindSphereCollisions(unsigned int system, const Vector& center, float radius, CObject** objects, int max_objects)
{
	return systems.find(system)->second.find_sphere_collisions(center, radius, objects, max_objects);
}

// The engine instance leaves its parent: an object of its own detaches, a
// part becomes one.
CObject* PhySys::DetachPart(INSTANCE_INDEX instance, const DetachParms& parms)
{
	DALib::Engine->destroy_joint(DALib::Engine->get_instance_parent(instance), instance);
	CObject* object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(instance));
	if (object->index == instance)
	{
		Detach(object, parms);
		return object;
	}
	return MakeDetachedPart(object, instance, parms);
}

// The engine instance goes: an object of its own is released, a part leaves
// its object's part list and its instance is destroyed.
void PhySys::DestroyPart(INSTANCE_INDEX instance)
{
	DALib::Engine->destroy_joint(DALib::Engine->get_instance_parent(instance), instance);
	CObject* object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(instance));
	if (object->index == instance)
	{
		object->Release();
		return;
	}

	for (auto it = object->parts.begin(); it != object->parts.end(); )
	{
		if (IsDescendant(instance, it->inst))
		{
			it = object->parts.erase(it);
		}
		else
		{
			++it;
		}
	}
	DALib::Engine->destroy_instance(instance);
}

void PhySys::ReMakePhysicalR(CObject* object, const CreateParms& parms, float radius)
{
	ReMakePhysical(object, parms, radius);
	if (parms.collisionState)
	{
		object->enable_collisions_r(true);
	}
}

void PhySys::UnMakePhysicalR(CObject* object)
{
	UnMakeObjectR(object);
}

void PhySys::Phantom::element_added(IVP_U_Set_Active<IVP_Real_Object>*, IVP_Real_Object* elem)
{
	if (callback)
	{
		if (const CObject* object = static_cast<const CObject*>(elem->client_data))
		{
			callback->enter(object);
		}
	}
}

void PhySys::Phantom::element_removed(IVP_U_Set_Active<IVP_Real_Object>*, IVP_Real_Object* elem)
{
	if (callback)
	{
		if (const CObject* object = static_cast<const CObject*>(elem->client_data))
		{
			callback->leave(object);
		}
	}
}

void PhySys::Phantom::pset_is_going_to_be_deleted(IVP_U_Set_Active<IVP_Real_Object>*)
{
	callback = nullptr;
}

// A box phantom of the half extents: the convex hull of its eight corners.
int PhySys::CreatePhantom(const PhantomParms& parms, const Vector& extents, void*& handle)
{
	IVP_Template_Real_Object templ;
	templ.set_nocoll_group_ident(parms.collisionGroup);
	templ.physical_unmoveable = static_cast<IVP_BOOL>(parms.unmoveable);
	PhysicalSystem& system = systems.find(parms.system)->second;

	Phantom* phantom = new Phantom;
	phantom->system = parms.system;

	{
		IVP_U_Point corners[8];
		corners[0].set(extents.x, extents.y, extents.z);
		corners[2].set(-extents.x, extents.y, extents.z);
		corners[4].set(extents.x, -extents.y, extents.z);
		corners[6].set(extents.x, extents.y, -extents.z);
		IVP_U_Vector<IVP_U_Point> points;
		for (int i = 0; i < 8; i += 2)
		{
			corners[i + 1].set(-corners[i].k[0], -corners[i].k[1], -corners[i].k[2]);
			points.add(&corners[i]);
			points.add(&corners[i + 1]);
		}

		IVP_SurfaceBuilder_Ledge_Soup builder;
		builder.insert_ledge(IVP_SurfaceBuilder_Pointsoup::convert_pointsoup_to_compact_ledge(&points));
		IVP_Template_Surbuild_LedgeSoup surbuild;
		surbuild.build_root_convex_hull = IVP_FALSE;
		surbuild.free_input_compact_ledges = IVP_TRUE;
		surbuild.link_to_input_compact_ledges = IVP_FALSE;
		surbuild.merge_points = IVP_SLMP_MERGE_AND_REALLOCATE;
		phantom->surface = builder.compile(&surbuild);
	}

	phantom->surfaceManager = new IVP_SurfaceManager_Polygon(phantom->surface);
	phantom->object = CreatePhantomPolygon(system, phantom->surfaceManager, &templ, parms.position, parms.orientation);
	ConvertToPhantom(phantom, parms);
	handle = phantom;
	return 0;
}

// A ball phantom of the radius.
int PhySys::CreatePhantom(const PhantomParms& parms, float radius, void*& handle)
{
	IVP_Template_Real_Object templ;
	templ.set_nocoll_group_ident(parms.collisionGroup);
	templ.physical_unmoveable = static_cast<IVP_BOOL>(parms.unmoveable);
	PhysicalSystem& system = systems.find(parms.system)->second;

	Phantom* phantom = new Phantom;
	phantom->system = parms.system;
	phantom->object = system.create_ball(parms.position, parms.orientation, radius, &templ);
	ConvertToPhantom(phantom, parms);
	handle = phantom;
	return 0;
}

// A phantom of the .sur part's surface.
int PhySys::CreatePhantom(const PhantomParms& parms, const PhyArch::Part& part, void*& handle)
{
	if (!part.surface)
	{
		COMMON_WARNING("%s", "Failed to create Phantom surface.");
		handle = nullptr;
		return 1;
	}

	Phantom* phantom = new Phantom;
	phantom->system = parms.system;
	IVP_Template_Real_Object templ;
	templ.set_nocoll_group_ident(parms.collisionGroup);
	templ.physical_unmoveable = static_cast<IVP_BOOL>(parms.unmoveable);
	PhysicalSystem& system = systems.find(parms.system)->second;
	phantom->surfaceManager = new IVP_SurfaceManager_Polygon(part.surface);
	phantom->object = CreatePhantomPolygon(system, phantom->surfaceManager, &templ, parms.position, parms.orientation);
	ConvertToPhantom(phantom, parms);
	handle = phantom;
	return 0;
}

void PhySys::DestroyPhantom(void* handle)
{
	Phantom* phantom = static_cast<Phantom*>(handle);
	if (!phantom)
	{
		return;
	}

	phantom->object->get_controller_phantom()->get_intruding_objects()->remove_listener_set_active(phantom);
	if (phantom->attached)
	{
		std::list<void*>& phantoms = phantom->attached->phantoms;
		for (auto it = phantoms.begin(); it != phantoms.end(); ++it)
		{
			if (*it == handle)
			{
				phantoms.erase(it);
				break;
			}
		}
	}
	delete phantom;
}

// On while the phantom's collision detection is.
bool PhySys::GetCollisionStatePhantom(void* const handle)
{
	const Phantom* phantom = static_cast<const Phantom*>(handle);
	if (phantom && phantom->object)
	{
		return phantom->object->is_collision_detection_enabled() != IVP_FALSE;
	}
	return false;
}

void PhySys::SetCollisionStatePhantom(void* handle, bool on)
{
	if (Phantom* phantom = static_cast<Phantom*>(handle))
	{
		phantom->object->enable_collision_detection(on ? IVP_TRUE : IVP_FALSE);
	}
}

// The phantom moves with the object (attached to its IVP object at the
// current distance); one it is attached to already lets it go first.
int PhySys::AttachPhantom(CObject* object, void* handle)
{
	Phantom* phantom = static_cast<Phantom*>(handle);
	if (!phantom)
	{
		return 1;
	}
	DetachPhantom(handle);

	IVP_U_Quat orientation;
	IVP_U_Point position;
	phantom->object->get_quat_world_f_object_AT(&orientation, &position);
	const float distance = (object->get_position() - to_vector(position)).magnitude();
	IVP_Object_Attach::attach_object(object->physical, phantom->object, distance);
	object->phantoms.push_back(handle);
	phantom->attached = object;
	return 0;
}

// The phantom moves on its own again: 1 when it is not attached. (As shipped:
// the phantom stayed the attached object's, a dangling pointer once the object
// was gone.)
int PhySys::DetachPhantom(void* handle)
{
	Phantom* phantom = static_cast<Phantom*>(handle);
	if (!phantom || !phantom->attached)
	{
		return 1;
	}

	CObject* const object = phantom->attached;
	phantom->attached = nullptr;
	object->phantoms.remove(handle);

	IVP_Template_Real_Object templ;
	templ.set_nocoll_group_ident(object->physical->nocoll_group_ident);
	templ.physical_unmoveable = IVP_TRUE;
	templ.material = material;
	IVP_Object_Attach::detach_object(phantom->object, &templ);
	return 0;
}

// The phantom is beamed to the position (its orientation kept).
int PhySys::SetPhantomPosition(void* handle, const Vector& position)
{
	Phantom* phantom = static_cast<Phantom*>(handle);
	if (!phantom)
	{
		return 1;
	}

	IVP_U_Point p;
	to_ivp(p, position);
	IVP_U_Quat orientation;
	IVP_U_Point old_position;
	phantom->object->get_quat_world_f_object_AT(&orientation, &old_position);
	phantom->object->beam_object_to_new_position(&orientation, &p, IVP_FALSE);
	return 0;
}

int PhySys::GetPhantomPosition(void* handle, Vector& position)
{
	Phantom* phantom = static_cast<Phantom*>(handle);
	if (!phantom)
	{
		return 1;
	}

	IVP_U_Quat orientation;
	IVP_U_Point p;
	phantom->object->get_quat_world_f_object_AT(&orientation, &p);
	position = to_vector(p);
	return 0;
}

// The object in a ball phantom nearest to its centre - the root of an
// intruding object of one of the types (CSimple::type bits), not the object
// 'ignore' - and its point nearest to the centre. False if there is none.
bool PhySys::GetClosestPhantomIntruderPos(void* handle, unsigned int types, unsigned int ignore, CSimple*& closest, Vector& position)
{
	Phantom* phantom = static_cast<Phantom*>(handle);
	if (!phantom || phantom->object->get_type() != IVP_BALL)
	{
		return false;
	}

	IVP_U_Point center;
	phantom->object->get_geom_center_world_space(&center);
	IVP_U_Set_Active<IVP_Mindist_Base>* mindists = phantom->object->get_controller_phantom()->get_intruding_mindists();
	float best = FLT_MAX;
	IVP_U_Set_Enumerator<IVP_Mindist_Base> it(mindists);
	while (IVP_Mindist_Base* mindist = it.get_next_element(mindists))
	{
		IVP_Synapse_Real* synapse = get_synapse(mindist, get_synapse(mindist, 0)->get_object() == phantom->object ? 1 : 0);
		IVP_Real_Object* object = synapse->get_object();
		if (object->get_controller_phantom())
		{
			continue;
		}
		CSimple* simple = CSimple::cast(GetRoot(static_cast<CObject*>(object->client_data)));
		if (!simple || !(simple->type & types) || simple->id == ignore)
		{
			continue;
		}

		IVP_U_Point point;
		CalcClosestPointOnSynapse(&center, synapse, &point);
		IVP_U_Float_Point d;
		d.subtract(&point, &center);
		const float distance = d.quad_length();
		if (distance < best)
		{
			best = distance;
			position = to_vector(point);
			closest = simple;
		}
	}
	return best < FLT_MAX;
}

// The environment is made by startup; the collision filter is not deleted
// with it.
PhysicalSystem::PhysicalSystem(unsigned int system) : IVP_Collision_Filter_Coll_Group_Ident(IVP_FALSE), system(system),
	environment(nullptr), refCount(0), unstepped(0.0)
{
}

void PhysicalSystem::event_object_deleted(IVP_Event_Object* event)
{
	if (CObject* object = static_cast<CObject*>(event->real_object->client_data))
	{
		moving.erase(object);
	}
}

void PhysicalSystem::event_object_created(IVP_Event_Object*)
{
}

// A collision of two game objects is kept for PhySys::GetCollisions; a
// projectile that collides leaves the simulation.
void PhysicalSystem::event_post_collision(IVP_Event_Collision* event)
{
	if (event->d_time_since_last_collision <= PhySys::MIN_TIME_BETWEEN_COLLISIONS)
	{
		return;
	}

	IVP_Contact_Situation* situation = event->contact_situation;
	PhySys::CollisionEvent collision;
	collision.objA = static_cast<CObject*>(situation->objects[0]->client_data);
	collision.objB = static_cast<CObject*>(situation->objects[1]->client_data);
	if (collision.objA && collision.objB)
	{
		const IVP_Compact_Edge* edge = situation->compact_edges[0];
		collision.partA = static_cast<unsigned int>(reinterpret_cast<uintptr_t>(edge->get_start_point(edge->get_compact_ledge())->get_client_data()));
		edge = situation->compact_edges[1];
		collision.partB = static_cast<unsigned int>(reinterpret_cast<uintptr_t>(edge->get_start_point(edge->get_compact_ledge())->get_client_data()));
		collision.position = to_vector(situation->contact_point_ws);
		collision.normal = to_vector(situation->surf_normal);
		collision.impulse = to_vector(situation->speed);
		collisions.push_back(collision);
	}
	if (CProjectile::cast(collision.objA))
	{
		collision.objA->physical->disable_simulation();
		collision.objA->enable_collisions_r(false);
	}
	if (CProjectile::cast(collision.objB))
	{
		collision.objB->physical->disable_simulation();
		collision.objB->enable_collisions_r(false);
	}
}

void PhysicalSystem::event_object_revived(IVP_Event_Object* event)
{
	if (CObject* object = static_cast<CObject*>(event->real_object->client_data))
	{
		moving.insert(object);
	}
}

void PhysicalSystem::event_object_frozen(IVP_Event_Object* event)
{
	moving.erase(static_cast<CObject*>(event->real_object->client_data));
}

// The library's filter (objects of one collision group do not collide), then
// PhySys's.
IVP_BOOL PhysicalSystem::check_objects_for_collision_detection(IVP_Real_Object* object0, IVP_Real_Object* object1)
{
	const IVP_BOOL result = IVP_Collision_Filter_Coll_Group_Ident::check_objects_for_collision_detection(object0, object1);
	if (PhySys::m_pCollisionFilter && result == IVP_TRUE)
	{
		return PhySys::m_pCollisionFilter(object0, object1);
	}
	return result;
}

void PhysicalSystem::environment_will_be_deleted(IVP_Environment*)
{
	environment = nullptr;
}

// The object's IVP polygon (with its surface manager), where the object is.
void PhysicalSystem::create_polygon(CObject* object, IVP_Template_Real_Object* templ)
{
	IVP_U_Point position;
	to_ivp(position, object->get_position());
	const IVP_U_Quat rotation = to_ivp(Quaternion(object->get_orientation()));
	if (!templ->material)
	{
		templ->material = PhySys::material;
	}
	object->physical = environment->create_polygon(reinterpret_cast<IVP_SurfaceManager*>(object->multipart), templ, &rotation, &position);
	object->system = system;
	object->physical->client_data = object;
}

IVP_Real_Object* PhysicalSystem::create_ball(const Vector& position, const Matrix& orientation, float radius, IVP_Template_Real_Object* templ)
{
	IVP_U_Point ivp_position;
	to_ivp(ivp_position, position);
	const IVP_U_Quat rotation = to_ivp(Quaternion(orientation));
	if (!templ->material)
	{
		templ->material = PhySys::material;
	}
	IVP_Template_Ball ball_templ;
	ball_templ.radius = radius;
	return environment->create_ball(&ball_templ, templ, &rotation, &ivp_position);
}

// The first Startup of the system makes its environment (with Digital Anvil's
// licence of the library): PhySys's look-ahead ranges and speed limits, no
// gravity, the system as its object and collision listener and its collision
// filter.
void PhysicalSystem::startup()
{
	if (refCount++ != 0)
	{
		return;
	}

	IVP_Application_Environment appl_env;
	appl_env.collision_filter = this;
	appl_env.performancecounter = new PhySys::PhyPerfCounter;
	environment = IVP_Environment_Manager::get_environment_manager()->create_environment(&appl_env, "digitalanvil", 0x11C2DE34);
	ivp_mindist_settings.max_spawned_mindist_count = PhySys::MAX_SPAWNED_MINDIST_COUNT;
	environment->set_delta_PSI_time(1.0f / PhySys::PHYSICAL_SIM_RATE);

	IVP_Range_Manager* range_manager = environment->get_range_manager();
	range_manager->look_ahead_time_world = PhySys::RMGR_LOOK_AHEAD_TIME_WORLD;
	range_manager->look_ahead_max_radius_world = PhySys::RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD;
	range_manager->look_ahead_min_distance_world = PhySys::RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD;
	range_manager->look_ahead_max_distance_world = PhySys::RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD;
	range_manager->look_ahead_min_seconds_world = PhySys::RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD;
	range_manager->look_ahead_time_intra = PhySys::RMGR_LOOK_AHEAD_TIME_INTRA;
	range_manager->look_ahead_max_radius_intra = PhySys::RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA;
	range_manager->look_ahead_min_distance_intra = PhySys::RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA;
	range_manager->look_ahead_max_distance_intra = PhySys::RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA;
	range_manager->look_ahead_min_seconds_intra = PhySys::RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA;

	IVP_U_Point gravity(0.0f, 0.0f, 0.0f);
	environment->set_gravity(&gravity);
	environment->add_listener_object_global(this);
	environment->add_listener_collision_global(this);

	IVP_Anomaly_Limits* limits = environment->get_anomaly_limits();
	limits->max_velocity = PhySys::ANOM_LIMITS_MAX_VELOCITY;
	limits->max_angular_velocity_per_psi = PhySys::ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI;
}

// The collisions of the last update go. Single player steps the time given
// (at most MAX_TIME_STEP). The others gather time until there is more than
// MIN_TIME_STEP, then step it in whole MAX_TIME_STEPs (the moving objects
// follow their IVP objects after each) and the rest. The moving objects
// follow their IVP objects.
void PhysicalSystem::update(float delta)
{
	collisions.clear();
	if (!SinglePlayer())
	{
		unstepped += delta;
		if (unstepped > MIN_TIME_STEP)
		{
			while (unstepped > MAX_TIME_STEP)
			{
				environment->simulate_variable_time_step(static_cast<IVP_FLOAT>(MAX_TIME_STEP));
				unstepped -= MAX_TIME_STEP;
				for (CObject* object : moving)
				{
					UpdateObject(object);
				}
			}
			if (unstepped > 1e-5f)
			{
				environment->simulate_variable_time_step(static_cast<IVP_FLOAT>(unstepped));
			}
			unstepped = 0.0;
		}
	}
	else
	{
		if (delta > MAX_TIME_STEP)
		{
			delta = static_cast<float>(MAX_TIME_STEP);
		}
		environment->simulate_variable_time_step(delta);
	}

	for (CObject* object : moving)
	{
		UpdateObject(object);
	}
}

// The first object the beam's last move hit (not of the beam's collision
// group): the beam goes to the hit, the collision is kept for
// PhySys::GetCollisions (the impulse: the beam's velocity relative to the
// hit surface). A beam longer than half the fudge starts half the fudge
// further back.
void PhysicalSystem::generate_collisions(CBeam* beam, const Vector& direction, float length)
{
	const char* group = beam->collisionGroup;
	Vector start = beam->get_last_pos();
	if (PhySys::BULLET_LENGTH_FUDGE * 0.5f < length)
	{
		length += PhySys::BULLET_LENGTH_FUDGE;
		start = start - direction * PhySys::BULLET_LENGTH_FUDGE * 0.5f;
	}

	IVP_Ray_Solver_Template templ;
	templ.ray_length = length;
	to_ivp(templ.ray_start_point, start);
	templ.ray_flags = IVP_RAY_SOLVER_ALL;
	templ.ray_normized_direction.set(direction.x, direction.y, direction.z);

	IVP_Ray_Solver_Min_Hash solver(&templ);
	solver.check_ray_against_all_objects_in_sim(environment);
	IVP_U_Min_Hash* hits = solver.get_result_min_hash();
	if (hits->counter <= 0)
	{
		return;
	}

	IVP_Ray_Hit* hit;
	while ((hit = static_cast<IVP_Ray_Hit*>(hits->find_min_elem())) != nullptr)
	{
		IVP_Real_Object* object = hit->hit_real_object;
		if ((!object->nocoll_group_ident[0] || !group[0] || strcmp(object->nocoll_group_ident, group) != 0) && object->client_data)
		{
			PhySys::CollisionEvent collision;
			const float distance = hits->find_min_value();
			collision.objA = static_cast<CObject*>(object->client_data);
			collision.partA = hit->hit_compact_ledge ? hit->hit_compact_ledge->get_client_data() : 0;
			collision.objB = beam;
			collision.partB = 0;
			beam->set_position(start + to_vector(templ.ray_normized_direction) * distance);
			collision.position = beam->get_position();

			IVP_U_Float_Point normal;
			IVP_Cache_Object* cache = object->get_cache_object();
			cache->transform_vector_to_world_coords(&hit->hit_surface_direction_os, &normal);
			cache->remove_reference();
			collision.normal = to_vector(normal);

			IVP_U_Point point;
			to_ivp(point, collision.position);
			IVP_U_Float_Point speed;
			collision.objA->physical->get_core()->get_surface_speed_ws(&point, &speed);
			collision.impulse = beam->get_velocity() - to_vector(speed);
			collisions.push_back(collision);
			break;
		}
		hits->remove_min();
	}
}

// The objects the ray from - to hits (at most max_hits; nearest first):
// where, the hit surface's direction in the world, the hit ledge's part.
int PhysicalSystem::find_ray_collisions(const Vector& from, const Vector& to, PhySys::RayHit* hits, int max_hits)
{
	Vector dir = to - from;
	const float length = dir.magnitude();
	dir /= length;

	IVP_Ray_Solver_Template templ;
	templ.ray_flags = IVP_RAY_SOLVER_ALL;
	templ.ray_length = length;
	to_ivp(templ.ray_start_point, from);
	templ.ray_normized_direction.set(dir.x, dir.y, dir.z);

	IVP_Ray_Solver_Min_Hash solver(&templ);
	solver.check_ray_against_all_objects_in_sim(environment);
	IVP_U_Min_Hash* result = solver.get_result_min_hash();
	int count = 0;
	IVP_Ray_Hit* hit;
	while ((hit = static_cast<IVP_Ray_Hit*>(result->find_min_elem())) != nullptr && count < max_hits)
	{
		if (CObject* object = static_cast<CObject*>(hit->hit_real_object->client_data))
		{
			hits[count].object = object;
			hits[count].position = from + dir * hit->hit_distance;
			hits[count].normal = object->get_orientation() * to_vector(hit->hit_surface_direction_os);
			hits[count].part = hit->hit_compact_ledge ? hit->hit_compact_ledge->get_client_data() : 0;
			count++;
		}
		result->remove(hit);
	}
	return count;
}

// The objects whose bounds the sphere touches (at most max_objects).
int PhysicalSystem::find_sphere_collisions(const Vector& center, float radius, CObject** objects, int max_objects)
{
	IVP_Sphere_Solver_Template templ;
	to_ivp(templ.center, center);
	templ.radius = radius;
	templ.max_traversal_depth = 4;
	IVP_Sphere_Solver solver;
	solver.check_sphere_against_environment(&templ, environment);
	int count = 0;
	for (int i = 0; i < solver.m_intruding_objects.len() && count < max_objects; i++)
	{
		if (CObject* object = static_cast<CObject*>(solver.m_intruding_objects.element_at(i)->client_data))
		{
			objects[count++] = object;
		}
	}
	return count;
}
