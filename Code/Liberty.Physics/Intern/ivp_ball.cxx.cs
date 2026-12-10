
using System;

namespace Liberty.Physics;

public unsafe class IVP_SurfaceManager_Ball : IVP_SurfaceManager
{
	private IVP_Compact_Ledge* compact_ledge;

	public override IVP_Compact_Ledge* get_single_convex() { return compact_ledge; }

	public override void get_mass_center(ref IVP_U_Float_Point mass_center_out)
	{
		mass_center_out.set_to_zero();
	}

	public override void get_radius_and_radius_dev_to_given_center(in IVP_U_Float_Point center, ref IVP_FLOAT radius, ref IVP_FLOAT radius_deviation)
	{
		throw ivp_fatal_error();
	}
	public override void get_rotation_inertia(ref IVP_U_Float_Point rotation_inertia_out) { throw ivp_fatal_error(); }

	public override void get_all_ledges_within_radius(in IVP_U_Point observer_position_object, IVP_DOUBLE radius,
		IVP_Compact_Ledge* root_ledge, IVP_Real_Object other_object, IVP_Compact_Ledge* other_reference_ledge,
		IVP_U_BigVector_Ptr<IVP_Compact_Ledge> resulting_ledges)
	{
		if (observer_position_object.quad_length() > radius * radius) return;
		resulting_ledges.add(compact_ledge);
	}

	public override void get_all_terminal_ledges(IVP_U_BigVector_Ptr<IVP_Compact_Ledge> resulting_ledges)
	{
		throw ivp_fatal_error();
	}

	public override void insert_all_ledges_hitting_ray(IVP_Ray_Solver ray_solver, IVP_Real_Object object_to_insert)
	{
		throw ivp_fatal_error();
	}

	public IVP_SurfaceManager_Ball()
	{
		int size = 32;
		compact_ledge = (IVP_Compact_Ledge*)ivp_malloc_aligned(size, 16);
		new Span<byte>(compact_ledge, size).Clear();
	}

	public override IVP_SURMAN_TYPE get_type() { return IVP_SURMAN_BALL; }
}

internal static class ivp_ball_cxx
{
	internal static readonly IVP_SurfaceManager_Ball ivp_surface_manager_ball_global = new IVP_SurfaceManager_Ball();
}

public partial class IVP_Ball
{
	internal IVP_Ball(IVP_Cluster father, IVP_Template_Ball tball, IVP_Template_Real_Object templ, in IVP_U_Quat rotation, in IVP_U_Point position)
		: base(father, null, templ, in rotation, in position)
	{
		this.set_type(IVP_BALL);
		this.extra_radius = (IVP_FLOAT)tball.radius + templ.extra_radius;
		this.surface_manager = ivp_ball_cxx.ivp_surface_manager_ball_global;
		this.init_object_core(father.get_environment(), templ);
		{
			IVP_Event_Object event_created = new IVP_Event_Object();
			event_created.real_object = this;
			event_created.environment = physical_core.environment;
			physical_core.environment.fire_event_object_created(event_created);
		}
	}
}
