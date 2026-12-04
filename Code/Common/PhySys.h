#pragma once

#ifndef PHYSYS_H
#define PHYSYS_H

#include <x86math/3dMath.h>

#include <ivp_physics.hxx>
#include <ivp_controller.hxx>
#include <ivp_phantom.hxx>

#include "CheapSet.h"
#include "Common.h"

/*
 * PhySys.h
 *
 * Common.dll's physics system on top of the Ipion physics library (IVP,
 * <ivp_physics.hxx>): the simulation of each star system (Startup / Update /
 * Shutdown by system id), the physical properties of objects (an object in
 * the simulation has an IVP_Real_Object, CObject::physical), phantoms
 * (volumes that report the objects entering and leaving them), ray and
 * sphere queries, the collisions of the last step, controllers that push the
 * cores of objects every step, and the remote controller of the ships a
 * client flies (RCBegin / RCSet / RCEnd).
 *
 * The tuning values are read from constants.ini ([PhySys]).
 */

struct CObject;
struct CSimple;
struct CBeam;

namespace PhyArch
{
	struct Part;
}

namespace PhySys
{
	// What an object with a phantom is told: an object came into the
	// phantom's volume or left it.
	struct CObjectCB
	{
		virtual void enter(const CObject* object) = 0;
		virtual void leave(const CObject* object) = 0;
	};

	// What a phantom is made with (CreatePhantom): the star system, where it
	// is and who is told about the objects that enter and leave it.
	struct PhantomParms
	{
		PhantomParms() : system(0), unmoveable(false), fullCollision(false), position(0.0f, 0.0f, 0.0f), callback(nullptr)
		{
			orientation.set_identity();
			collisionGroup[0] = 0;
		}

		unsigned int system;
		bool unmoveable;					// the template's physical_unmoveable (pub::Phantom::Create: true)
		bool fullCollision;					// the phantom template's full_collision (the shield's intruder checker, mines, guided munitions: true)
		char collisionGroup[10];
		Vector position;
		Matrix orientation;
		CObjectCB* callback;
	};

	// What a part that comes off its object is made physical with
	// (CEquipmentObj, debris).
	struct DetachParms
	{
		DetachParms();

		float linearDamping;
		Vector angularDamping;
		char collisionGroup[8];
		float mass;
		bool hasInertia;					// 'inertia' is the moment of inertia (else the physics' own)
		Vector inertia;
	};

	// One hit of FindRayCollisions / FindRayIntersect: the object, where the
	// ray hit it, the hit surface's normal and the part.
	struct RayHit
	{
		CObject* object;
		Vector position;
		Vector normal;
		unsigned int part;
	};

	// One collision of the last physics step: the two objects, their parts,
	// the point, the normal and the impulse.
	struct CollisionEvent
	{
		CObject* objA;
		CObject* objB;
		unsigned int partA;
		unsigned int partB;
		Vector position;
		Vector normal;
		Vector impulse;
	};

	// A controller of the cores of game objects: Register() adds the core of
	// an object, push() and rotate() push it. The derived classes do their
	// work in do_simulation_controller.
	struct COMMON_DEC Controller : private IVP_Controller_Dependent
	{
		Controller();
		virtual ~Controller();

		static void Register(Controller* controller, CObject* object);
		static void UnRegister(Controller* controller);

		void push(const Vector& force, float time);
		void rotate(const Vector& torque, float time);

	protected:
		virtual void core_is_going_to_be_deleted_event(IVP_Core* core);
		virtual IVP_U_Vector<IVP_Core>* get_associated_controlled_cores();
		virtual IVP_CONTROLLER_PRIORITY get_controller_priority();

		void wakeup();

	public:
		IVP_U_Vector<IVP_Core> cores;		// the controlled cores
		unsigned int unknown0C;
	};

	// Switches the collisions of a game object on and off through its IVP
	// object (CObject::physical): an object whose collisions are switched on
	// while something intrudes it becomes an IVP phantom first, counts the
	// mindists that enter and leave it (it listens to its own phantom) and
	// becomes a real object again once nothing intrudes - unless its
	// archetype asks for phantom physics.
	class COMMON_DEC PhyCollisionStateManager final : private IVP_Listener_Phantom
	{
	public:
		PhyCollisionStateManager(CObject* object);
		~PhyCollisionStateManager();

		void enable_collisions(bool enable, bool force);
		bool get_actual_collision_state() const;
		bool get_desired_collision_state() const;

		int get_intruding_cobjs(bool recurse, CheapSet<CObject*, std::less<CObject*>>& intruders);

		virtual void mindist_entered_volume(IVP_Controller_Phantom* phantom, IVP_Mindist_Base* mindist);
		virtual void mindist_left_volume(IVP_Controller_Phantom* phantom, IVP_Mindist_Base* mindist);
		virtual void phantom_is_going_to_be_deleted_event(IVP_Controller_Phantom* phantom);

		void update(float delta);

	protected:
		IVP_Real_Object* get_other_object(IVP_Mindist_Base* mindist);
		CObject* mindist_to_cobject(IVP_Mindist_Base* mindist);

	public:
		CObject* cobject;					// the object
		int intruders;						// the mindists inside the phantom (entered - left)
		float intrudedTime;					// how long the phantom has been intruded
		bool phantomPhysics;				// the archetype's phantom_physics: it stays a phantom
	};

	COMMON_DEC extern float ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI;
	COMMON_DEC extern float ANOM_LIMITS_MAX_VELOCITY;
	COMMON_DEC extern float BULLET_LENGTH_FUDGE;
	COMMON_DEC extern Vector DEFAULT_ANGULAR_DAMPING;
	COMMON_DEC extern float DEFAULT_LINEAR_DAMPING;
	COMMON_DEC extern float GOLEM_ANGULAR_DAMP_FACTOR;
	COMMON_DEC extern Vector GOLEM_CHILD_ANGULAR_DAMP;
	COMMON_DEC extern float GOLEM_CHILD_LINEAR_DAMP;
	COMMON_DEC extern float GOLEM_CHILD_MASS;
	COMMON_DEC extern float GOLEM_DAMP_FACTOR;
	COMMON_DEC extern float GOLEM_DELTA_ORIENTATION;
	COMMON_DEC extern float GOLEM_FORCE_FACTOR;
	COMMON_DEC extern float GOLEM_MAX_DELTA_POSITION;
	COMMON_DEC extern float GOLEM_MAX_TORQUE;
	COMMON_DEC extern Vector GOLEM_MAX_TRANSLATION_FORCE;
	COMMON_DEC extern float GOLEM_TORQUE_FACTOR;
	COMMON_DEC extern double MATERIAL_ELASTICITY;
	COMMON_DEC extern double MATERIAL_FRICTION;
	COMMON_DEC extern int MAX_SPAWNED_MINDIST_COUNT;
	COMMON_DEC extern double MIN_TIME_BETWEEN_COLLISIONS;
	COMMON_DEC extern float PHYSICAL_SIM_RATE;
	COMMON_DEC extern float RC_MAX_DELTA_ORIENTATION;
	COMMON_DEC extern float RC_MAX_DELTA_POSITION;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_TIME_INTRA;
	COMMON_DEC extern float RMGR_LOOK_AHEAD_TIME_WORLD;

	// Decides whether two physics objects collide (the server sets it).
	COMMON_DEC extern IVP_BOOL (*m_pCollisionFilter)(IVP_Real_Object* a, IVP_Real_Object* b);

	// The physical properties an object is made physical with (BuildIVP_Real
	// / BuildIVP_Sphere / ReMakePhysicalR).
	struct CreateParms
	{
		CreateParms() : mass(1.0f), linearDamping(DEFAULT_LINEAR_DAMPING), angularDamping(DEFAULT_ANGULAR_DAMPING),
			system(0), animTechnique(2), unmoveable(false), collisionState(true), hasInertia(false),
			momentOfInertia(0.0f, 0.0f, 0.0f)
		{
			collisionGroup[0] = 0;
		}

		float mass;
		float linearDamping;
		Vector angularDamping;
		unsigned int system;
		int animTechnique;					// how a loose part below the object follows it (CObject::AnimTechnique: 1 golem, 2 attached)
		bool unmoveable;					// the template's physical_unmoveable (static solars, asteroids)
		bool collisionState;
		char collisionGroup[IVP_NO_COLL_GROUP_STRING_LEN + 1];	// IVP's group ident (up to 8 characters) and a terminator
		bool hasInertia;					// momentOfInertia is the moment of inertia (else the physics' own)
		Vector momentOfInertia;
	};

	inline DetachParms::DetachParms() : linearDamping(DEFAULT_LINEAR_DAMPING), angularDamping(DEFAULT_ANGULAR_DAMPING),
		mass(1.0f), hasInertia(false), inertia(0.0f, 0.0f, 0.0f)
	{
		collisionGroup[0] = 0;
	}

	// The simulation of a star system.
	COMMON_DEC void Startup(unsigned int system);
	COMMON_DEC void Update(unsigned int system, float delta);
	COMMON_DEC void Shutdown(unsigned int system);
	COMMON_DEC bool AnyActive();
	COMMON_DEC unsigned int MovingObjectCount(unsigned int system);

	// The time of a star system's simulation. The name is in parentheses
	// because <windows.h> defines GetCurrentTime() as a macro.
	COMMON_DEC IVP_Time (GetCurrentTime)(unsigned int system);

	// Objects in the simulation (R: with the objects attached to them).
	COMMON_DEC void BuildIVP_Real(CObject* object, const CreateParms& parms);
	COMMON_DEC void BuildIVP_Sphere(CObject* object, float radius, const CreateParms& parms);
	COMMON_DEC void ReMakePhysicalR(CObject* object, const CreateParms& parms, float mass);
	COMMON_DEC void UnMakePhysicalR(CObject* object);
	COMMON_DEC void DeactivatePhysics(CObject* object);
	COMMON_DEC void DeactivatePhysicsR(CObject* object);
	COMMON_DEC void Wakeup(CObject* object);
	COMMON_DEC void BeamR(CObject* object, const Vector& position, const Matrix& orientation, bool wake);
	COMMON_DEC void Attach(CObject* parent, CObject* child);
	COMMON_DEC void Detach(CObject* object, const DetachParms& parms);

	// Physical properties.
	COMMON_DEC float GetMass(const CObject* object);
	COMMON_DEC void SetMass(CObject* object, float mass);
	COMMON_DEC Vector GetMomentOfInertia(const CObject* object);
	COMMON_DEC void SetMomentOfInertia(CObject* object, const Vector& inertia);
	COMMON_DEC Vector GetCenterOfMass(const CObject* object);
	COMMON_DEC float GetRadiusR(const CObject* object, bool recurse, Vector& center);
	COMMON_DEC void GetDamping(const CObject* object, float& linear, Vector& angular);
	COMMON_DEC void SetDamping(CObject* object, float linear, const Vector& angular);
	COMMON_DEC const char* GetCollisionGroup(const CObject* object);
	COMMON_DEC void SetCollisionGroup(CObject* object, const char* const group);
	COMMON_DEC bool GetCollisionState(const CObject* object);
	COMMON_DEC void SetCollisionState(CObject* object, bool state);

	// Movement.
	COMMON_DEC Vector GetVelocity(const CObject* object);
	COMMON_DEC Vector GetAngularVelocityOS(const CObject* object);
	COMMON_DEC void AddToVelocity(CObject* object, const Vector& velocity);
	COMMON_DEC void AddToAngularVelocityOS(CObject* object, const Vector& velocity);
	COMMON_DEC void AddImpulseAtPoint(CObject* object, const Vector& impulse, const Vector& point);
	COMMON_DEC void LinearImpulse(CObject* object, const Vector& impulse, float scale);
	COMMON_DEC void AngularImpulse(CObject* object, const Vector& impulse, float scale);
	COMMON_DEC void AngularImpulseOS(CObject* object, const Vector& impulse, float scale);

	// Phantoms: made in a star system (a box of a part, a box of a size or a
	// sphere of a radius), attached to an object to move with it.
	COMMON_DEC int CreatePhantom(const PhantomParms& parms, const PhyArch::Part& part, void*& phantom);
	COMMON_DEC int CreatePhantom(const PhantomParms& parms, const Vector& size, void*& phantom);
	COMMON_DEC int CreatePhantom(const PhantomParms& parms, float radius, void*& phantom);
	COMMON_DEC void DestroyPhantom(void* phantom);
	COMMON_DEC int AttachPhantom(CObject* object, void* phantom);
	COMMON_DEC int DetachPhantom(void* phantom);
	COMMON_DEC bool GetCollisionStatePhantom(void* const phantom);
	COMMON_DEC void SetCollisionStatePhantom(void* phantom, bool state);
	COMMON_DEC bool GetClosestPhantomIntruderPos(void* phantom, unsigned int object_types, unsigned int ignore,
		CSimple*& intruder, Vector& position);

	// Queries and collisions.
	COMMON_DEC int FindRayCollisions(unsigned int system, const Vector& start, const Vector& end, RayHit* hits, int max_hits);
	COMMON_DEC int FindRayIntersect(CObject* object, const Vector& start, const Vector& end, RayHit* hits, int max_hits);
	COMMON_DEC int FindSphereCollisions(unsigned int system, const Vector& center, float radius, CObject** objects, int max_objects);
	COMMON_DEC void GenerateCollisions(CBeam* beam);
	COMMON_DEC void GetCollisions(unsigned int system, const CollisionEvent*& begin, const CollisionEvent*& end);

	// The remote controller of a ship a client flies (<Common/CRemotePhysicsController.h>).
	COMMON_DEC void RCBegin(CSimple* object, const Vector& position, const Vector& velocity, const Quaternion& orientation,
		const Vector& angular_velocity);
	COMMON_DEC void RCSet(CSimple* object, const Vector& position, const Quaternion& orientation, double time);
	COMMON_DEC void RCEnd(CSimple* object);
}

#endif // PHYSYS_H
