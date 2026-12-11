using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Physics;

public sealed class PhysicsSurface
{
	private const int MAX_CONVEX_POINTS = 8;

	internal IVP_Compact_Surface compact;
	private int references;

	private PhysicsSurface(IVP_Compact_Surface compact)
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

		IVP_U_Vector<IVP_U_Point> vector = new();
		for (int i = 0; i < count; i++)
		{
			IVP_U_Point p = default;
			p.set(points[i].X, points[i].Y, points[i].Z);
			p.hesse_val = 0.0f;
			vector.add(p);
		}

		IVP_SurfaceBuilder_Ledge_Soup builder = new();
		builder.insert_ledge(IVP_SurfaceBuilder_Pointsoup.convert_pointsoup_to_compact_ledge(vector));
		return new PhysicsSurface(builder.compile());
	}

	public static PhysicsSurface FromBytes(ReadOnlySpan<byte> bytes)
	{
		return new PhysicsSurface(IVP_Compact_Surface_Reader.read(bytes));
	}

	public void AddRef()
	{
		references++;
	}

	public void Release()
	{
		if (--references == 0)
		{
			compact = null;
		}
	}
}

public sealed class PhysicsShape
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

	private void RemoveMissingParts(IVP_U_BigVector<IVP_Compact_Ledge> ledges)
	{
		for (int i = ledges.len() - 1; i >= 0; i--)
		{
			if (!PartPresent((uint)ledges.element_at(i).get_client_data()))
			{
				ledges.remove_at(i);
			}
		}
	}

	private sealed class SurfaceManager : IVP_SurfaceManager_Polygon
	{
		private readonly PhysicsShape shape;

		public SurfaceManager(IVP_Compact_Surface compact_surface, PhysicsShape shape) : base(compact_surface)
		{
			this.shape = shape;
		}

		public override void get_all_ledges_within_radius(in IVP_U_Point observer_os, IVP_DOUBLE radius, IVP_Compact_Ledge root_ledge,
			IVP_Compact_Ledge other_reference_ledge, IVP_U_BigVector<IVP_Compact_Ledge> resulting_ledges)
		{
			base.get_all_ledges_within_radius(in observer_os, radius, root_ledge, other_reference_ledge, resulting_ledges);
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

		public override bool check_ray_against_compact_ledge_os(IVP_Compact_Ledge ledge_to_compare)
		{
			if (shape.PartPresent((uint)ledge_to_compare.get_client_data()))
			{
				return base.check_ray_against_compact_ledge_os(ledge_to_compare);
			}
			return false;
		}
	}
}
