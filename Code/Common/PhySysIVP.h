#pragma once

#ifndef PHYSYSIVP_H
#define PHYSYSIVP_H

#include <ivp_physics.hxx>
#include <ivp_templates.hxx>
#include <ivp_controller_golem.hxx>
#include <ivp_phantom.hxx>
#include <ivp_cache_object.hxx>
#include <ivp_mindist_intern.hxx>
#include <ivp_compact_ledge.hxx>
#include <ivp_compact_surface.hxx>
#include <ivp_surman_polygon.hxx>
#include <ivp_template_surbuild.hxx>
#include <ivp_surbuild_pointsoup.hxx>
#include <ivp_surbuild_ledge_soup.hxx>
#include <ivp_material.hxx>
#include <ivp_listener_object.hxx>
#include <ivp_listener_collision.hxx>
#include <ivp_collision_filter.hxx>
#include <ivp_ray_solver.hxx>
#include <ivp_object_attach.hxx>
#include <ivp_range_manager.hxx>
#include <ivp_anomaly_manager.hxx>
#include <ivp_performancecounter.hxx>
#include <ivp_sphere_solver.hxx>

#include <x86math/3dMath.h>

#include "PhySys.h"

/*
 * PhySysIVP.h
 *
 * Private to Common.dll: the IVP library as the physics units use it, and
 * what Freelancer adds to it - the conversions of the DA math types, the
 * surface manager of a game object's IVP polygon and the performance
 * counter each environment gets.
 *
 * Six of the IVP headers have no include guard of their own (ivp_templates,
 * ivp_compact_ledge, ivp_listener_collision, ivp_object_attach,
 * ivp_range_manager, and ivu_string through them): include them only
 * through this header.
 */

struct CObject;

namespace PhySys
{
	// The surface manager of a game object's IVP polygon (BuildPartIVP_Real
	// and the detached parts make one with the .sur part's surface and the
	// object): its ledge searches are its own.
	class PhySurfaceManager : public IVP_SurfaceManager_Polygon
	{
	public:
		PhySurfaceManager(const IVP_Compact_Surface* surface, CObject* object) : IVP_SurfaceManager_Polygon(surface), object(object)
		{
		}

		void get_all_ledges_within_radius(const IVP_U_Point* observer_os, IVP_DOUBLE radius, const IVP_Compact_Ledge* root_ledge,
			IVP_Real_Object* other_object, const IVP_Compact_Ledge* other_reference_ledge, IVP_U_BigVector<IVP_Compact_Ledge>* resulting_ledges);
		void get_all_terminal_ledges(IVP_U_BigVector<IVP_Compact_Ledge>* resulting_ledges);
		void insert_all_ledges_hitting_ray(IVP_Ray_Solver* ray_solver, IVP_Real_Object* object);

		CObject* object;
	};

	// The performance counter PhysicalSystem::startup gives each environment:
	// it counts nothing and is deleted with the environment.
	class PhyPerfCounter : public IVP_PerformanceCounter
	{
	public:
		PhyPerfCounter();

		void start_pcount();
		void pcount(IVP_PERFORMANCE_ELEMENT element);
		void stop_pcount();
		void environment_is_going_to_be_deleted(IVP_Environment* environment);
		void reset_and_print_performance_counters(IVP_Time current_time);

		int unknown04;
		bool unknown08;
	};

	// The material of every physics object (Startup makes it, the last
	// Shutdown deletes it).
	extern IVP_Material* material;
}

// The DA math types as IVP's and back. The DA Quaternion keeps w first, IVP's
// last. (An IVP_U_Point is an IVP_U_Float_Point: IVP_NO_DOUBLE.)
inline Vector to_vector(const IVP_U_Float_Point& point)
{
	return Vector(point.k[0], point.k[1], point.k[2]);
}

inline void to_ivp(IVP_U_Point& point, const Vector& v)
{
	point.set(v.x, v.y, v.z);
}

inline void to_ivp(IVP_U_Quat& quat, const Quaternion& q)
{
	quat.x = q.x;
	quat.y = q.y;
	quat.z = q.z;
	quat.w = q.w;
}

inline IVP_U_Quat to_ivp(const Quaternion& q)
{
	IVP_U_Quat result;
	result.x = q.x;
	result.y = q.y;
	result.z = q.z;
	result.w = q.w;
	return result;
}

#endif // PHYSYSIVP_H
