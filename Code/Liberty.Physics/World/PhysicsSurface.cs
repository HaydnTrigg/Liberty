using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Physics;

public sealed unsafe class PhysicsSurface
{
	private const int MAX_CONVEX_POINTS = 8;

	internal IVP_Compact_Surface* compact;
	private int references;

	private PhysicsSurface(IVP_Compact_Surface* compact)
	{
		this.compact = compact;
		references = 1;
	}


	public static PhysicsSurface FromConvexPoints(ReadOnlySpan<Vector> points)
	{
		int count = points.Length;
		if (count > MAX_CONVEX_POINTS)
		{
			throw ivp_fatal_error();
		}

		IVP_U_Point* p = stackalloc IVP_U_Point[MAX_CONVEX_POINTS];
		IVP_U_Vector_Ptr<IVP_U_Point> vector = new();
		for (int i = 0; i < count; i++)
		{
			p[i].set(points[i].X, points[i].Y, points[i].Z);
			p[i].hesse_val = 0.0f;
			vector.add(&p[i]);
		}

		IVP_SurfaceBuilder_Ledge_Soup builder = new();
		builder.insert_ledge(IVP_SurfaceBuilder_Pointsoup.convert_pointsoup_to_compact_ledge(vector));
		IVP_Template_Surbuild_LedgeSoup templ = new();
		templ.build_root_convex_hull = IVP_FALSE;
		templ.free_input_compact_ledges = IVP_TRUE;
		templ.link_to_input_compact_ledges = IVP_FALSE;
		templ.merge_points = IVP_SURBUILD_LEDGE_SOUP_MERGE_POINT_TYPES.IVP_SLMP_MERGE_AND_REALLOCATE;

		return new PhysicsSurface(builder.compile(templ));
	}

	public static PhysicsSurface FromBytes(ReadOnlySpan<byte> bytes)
	{
		IVP_Compact_Surface* compact = (IVP_Compact_Surface*)ivp_malloc_aligned(bytes.Length, 16);
		bytes.CopyTo(new Span<byte>(compact, bytes.Length));
		return new PhysicsSurface(compact);
	}

	public void AddRef()
	{
		references++;
	}

	public void Release()
	{
		if (--references == 0)
		{
			ivp_free_aligned(compact);
			compact = null;
		}
	}
}

public sealed unsafe class PhysicsShape
{
	internal readonly IVP_SurfaceManager_Polygon manager;
	private readonly PhysicsSurface surface;
	private readonly object? user;

	public PhysicsShape(PhysicsSurface surface, object? user)
	{
		manager = new SurfaceManager(surface.compact, this);
		this.surface = surface;
		this.user = user;
		surface.AddRef();
	}


	public void Destroy()
	{
		surface.Release();
	}

	private bool PartPresent(uint part)
	{
		return PhysicsCallbacks.PartPresent(user, part);
	}

	private void RemoveMissingParts(IVP_U_BigVector_Ptr<IVP_Compact_Ledge> ledges)
	{
		for (int i = ledges.len() - 1; i >= 0; i--)
		{
			if (!PartPresent((uint)ledges.element_at(i)->get_client_data()))
			{
				ledges.remove_at(i);
			}
		}
	}

	private sealed class SurfaceManager : IVP_SurfaceManager_Polygon
	{
		private readonly PhysicsShape shape;

		public SurfaceManager(IVP_Compact_Surface* compact_surface, PhysicsShape shape) : base(compact_surface)
		{
			this.shape = shape;
		}

		public override void get_all_ledges_within_radius(in IVP_U_Point observer_os, IVP_DOUBLE radius, IVP_Compact_Ledge* root_ledge,
			IVP_Real_Object other_object, IVP_Compact_Ledge* other_reference_ledge, IVP_U_BigVector_Ptr<IVP_Compact_Ledge> resulting_ledges)
		{
			base.get_all_ledges_within_radius(in observer_os, radius, root_ledge, other_object, other_reference_ledge, resulting_ledges);
			shape.RemoveMissingParts(resulting_ledges);
		}

		public override void get_all_terminal_ledges(IVP_U_BigVector_Ptr<IVP_Compact_Ledge> resulting_ledges)
		{
			base.get_all_terminal_ledges(resulting_ledges);
			shape.RemoveMissingParts(resulting_ledges);
		}

		public override void insert_all_ledges_hitting_ray(IVP_Ray_Solver ray_solver, IVP_Real_Object @object)
		{
			RaySolver_MaskedSurface ray_solver_os = new(ray_solver, @object, shape);
			ray_solver_os.check_ray_against_compact_surface_os(compact_surface);
		}
	}

	private sealed class RaySolver_MaskedSurface : IVP_Ray_Solver_Os
	{
		private readonly PhysicsShape shape;

		public RaySolver_MaskedSurface(IVP_Ray_Solver ray_solver, IVP_Real_Object @object, PhysicsShape shape) : base(ray_solver, @object)
		{
			this.shape = shape;
		}

		public override IVP_BOOL check_ray_against_compact_ledge_os(IVP_Compact_Ledge* ledge_to_compare)
		{
			if (shape.PartPresent((uint)ledge_to_compare->get_client_data()))
			{
				return base.check_ray_against_compact_ledge_os(ledge_to_compare);
			}
			return IVP_FALSE;
		}
	}
}
