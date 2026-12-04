#include "CObject.h"
#include "PhySysIVP.h"

/*
 * PhyRaySolver.cpp
 *
 * The ledge searches of a game object's surface manager and the ray solver
 * it tests the object's ledges with: both hide the ledges of the parts the
 * object no longer has. A ledge's client data is its part's id (PhyArch's
 * .sur parts); CObject::part_to_inst gives -1 for a part that is not listed.
 */

namespace PhySys
{
	// The ray solver of PhySurfaceManager::insert_all_ledges_hitting_ray:
	// IVP's per-object ray solver, masked by the parts of the surface
	// manager's object.
	class RaySolver_MaskedSurface : public IVP_Ray_Solver_Os
	{
	public:
		RaySolver_MaskedSurface(IVP_Ray_Solver* ray_solver, IVP_Real_Object* object, PhySurfaceManager* surface_manager) :
			IVP_Ray_Solver_Os(ray_solver, object), surface_manager(surface_manager)
		{
		}

		IVP_BOOL check_ray_against_compact_ledge_os(const IVP_Compact_Ledge* ledge_to_compare) override;

		PhySurfaceManager* surface_manager;
	};
}

namespace
{
	// Drops the ledges of the parts the object does not have.
	void RemoveMissingParts(const CObject* object, IVP_U_BigVector<IVP_Compact_Ledge>* ledges)
	{
		for (int i = ledges->len() - 1; i >= 0; i--)
		{
			if (object->part_to_inst(ledges->element_at(i)->get_client_data()) == -1)
			{
				ledges->remove_at(i);
			}
		}
	}
}

void PhySys::PhySurfaceManager::insert_all_ledges_hitting_ray(IVP_Ray_Solver* ray_solver, IVP_Real_Object* object)
{
	RaySolver_MaskedSurface ray_solver_os(ray_solver, object, this);
	ray_solver_os.check_ray_against_compact_surface_os(compact_surface);
}

IVP_BOOL PhySys::RaySolver_MaskedSurface::check_ray_against_compact_ledge_os(const IVP_Compact_Ledge* ledge_to_compare)
{
	if (surface_manager->object->part_to_inst(ledge_to_compare->get_client_data()) != -1)
	{
		return IVP_Ray_Solver_Os::check_ray_against_compact_ledge_os(ledge_to_compare);
	}
	return IVP_FALSE;
}

void PhySys::PhySurfaceManager::get_all_ledges_within_radius(const IVP_U_Point* observer_os, IVP_DOUBLE radius,
	const IVP_Compact_Ledge* root_ledge, IVP_Real_Object* other_object, const IVP_Compact_Ledge* other_reference_ledge,
	IVP_U_BigVector<IVP_Compact_Ledge>* resulting_ledges)
{
	IVP_SurfaceManager_Polygon::get_all_ledges_within_radius(observer_os, radius, root_ledge, other_object, other_reference_ledge,
		resulting_ledges);
	RemoveMissingParts(object, resulting_ledges);
}

void PhySys::PhySurfaceManager::get_all_terminal_ledges(IVP_U_BigVector<IVP_Compact_Ledge>* resulting_ledges)
{
	IVP_SurfaceManager_Polygon::get_all_terminal_ledges(resulting_ledges);
	RemoveMissingParts(object, resulting_ledges);
}
