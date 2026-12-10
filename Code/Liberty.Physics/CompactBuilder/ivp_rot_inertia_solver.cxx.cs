using static Liberty.Physics.ivp_rot_inertia_solver_cxx;

namespace Liberty.Physics;

public unsafe ref partial struct IVP_Compact_Ledge_Mass_Center_Solver
{
	public IVP_Compact_Ledge_Mass_Center_Solver(in IVP_U_Matrix transform_in)
	{
		transform = ref transform_in;
		msum = 0.0f;
		mzsum = 0.0f;
		mzzsum = 0.0f;
	}

	public void integrate_triangle(IVP_Compact_Ledge* ledge, IVP_Compact_Triangle* triangle, int x, int y, int z)
	{
		IVP_U_Point hesse2 = default;
		IVP_Compact_Edge* edge = triangle->get_first_edge();
		IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(edge, ledge, ref hesse2);
		hesse2.normize();
		ref IVP_U_Point hesse = ref hesse2;

		IVP_DOUBLE fzdy;
		IVP_DOUBLE fydz;
		IVP_BOOL three_edge_area;

		if ((IVP_DOUBLE)(IVP_Inline_Math.fabsd(hesse.k[z])) < (IVP_DOUBLE)(IVP_Inline_Math.fabsd(hesse.k[y])))
		{
			three_edge_area = IVP_FALSE;
			fydz = 0.5f * hesse.k[z] / hesse.k[y];
			fzdy = 0.0f;
		}
		else
		{
			three_edge_area = IVP_TRUE;
			if (IVP_Inline_Math.fabsd(hesse.k[z]) > P_DOUBLE_RES)
			{
				fzdy = -0.5f * hesse.k[y] / hesse.k[z];
			}
			else
			{
				fzdy = 0.0f;
			}
			fydz = 0.0f;
		}
		int l;
		IVP_DOUBLE area_msum = 0.0f;
		IVP_DOUBLE area_mzsum = 0.0f;
		IVP_DOUBLE area_mzzsum = 0.0f;
		for (l = 0; l < 3; l++)
		{
			IVP_U_Float_Point p0 = default, p1 = default;
			{
				IVP_Compact_Edge* e = triangle->get_edge(l);
				IVP_Compact_Edge* en = e->get_next();
				IVP_U_Float_Point* p0_object = IVP_Compact_Ledge_Solver.give_object_coords(e, ledge);
				IVP_U_Float_Point* p1_object = IVP_Compact_Ledge_Solver.give_object_coords(en, ledge);
				transform.vimult4(in *p0_object, ref p0);
				transform.vimult4(in *p1_object, ref p1);
			}

			IVP_U_Point vec = default; vec.subtract(in p1, in p0);
			if (IVP_Inline_Math.fabsd(vec.k[x]) < P_DOUBLE_RES * vec.real_length())
			{
				continue;
			}
			IVP_DOUBLE lydx = vec.k[y] / vec.k[x];
			IVP_DOUBLE ly0 = p0.k[y] - lydx * p0.k[x];

			IVP_DOUBLE ka, kb, kc;
			if (three_edge_area != IVP_FALSE)
			{
				ka = fzdy * ly0 * ly0;
				kb = fzdy * 2.0f * ly0 * lydx;
				kc = fzdy * lydx * lydx;
			}
			else
			{
				IVP_DOUBLE lzdx = vec.k[z] / vec.k[x];
				IVP_DOUBLE lz0 = p0.k[z] - lzdx * p0.k[x];
				ka = (ly0 + fydz * lz0) * lz0;
				kb = ly0 * lzdx + lydx * lz0 + 2.0f * fydz * lz0 * lzdx;
				kc = (lydx + fydz * lzdx) * lzdx;
			}
			IVP_DOUBLE x0 = p0.k[x];
			IVP_DOUBLE x1 = p1.k[x];
			IVP_DOUBLE dx = x1 - x0;
			IVP_DOUBLE dx2 = (x1 * x1 - x0 * x0) * .5f;
			IVP_DOUBLE dx3 = (x1 * x1 * x1 - x0 * x0 * x0) * (1.0f / 3.0f);
			IVP_DOUBLE dx4 = (x1 * x1 * x1 * x1 - x0 * x0 * x0 * x0) * .25f;
			IVP_DOUBLE dx5 = (x1 * x1 * x1 * x1 * x1 - x0 * x0 * x0 * x0 * x0) * .2f;
			IVP_DOUBLE f = dx * ka + dx2 * kb + dx3 * kc;
			IVP_DOUBLE k = dx2 * ka + dx3 * kb + dx4 * kc;
			IVP_DOUBLE m = dx3 * ka + dx4 * kb + dx5 * kc;
			area_msum += f;
			area_mzsum += k;
			area_mzzsum += m;
		}
		msum += area_msum;
		mzsum += area_mzsum;
		mzzsum += area_mzzsum;
	}
}

public unsafe partial struct IVP_Compact_Ledge_Find_Mass_Center
{
	public IVP_Compact_Ledge_Find_Mass_Center()
	{
		sum_det = 0.0f;
		qsum_surface = 0.0f;
		sum_mass.set_to_zero();
	}

	public void integrate_triangle(IVP_Compact_Ledge* ledge, IVP_Compact_Triangle* triangle)
	{
		IVP_Compact_Edge* edge = triangle->get_first_edge();
		IVP_U_Float_Point* p0 = IVP_Compact_Ledge_Solver.give_object_coords(edge, ledge);
		IVP_U_Float_Point* p1 = IVP_Compact_Ledge_Solver.give_object_coords(edge->get_next(), ledge);
		IVP_U_Float_Point* p2 = IVP_Compact_Ledge_Solver.give_object_coords(edge->get_prev(), ledge);

		IVP_U_Float_Point surface_normal = default; surface_normal.inline_set_vert_to_area_defined_by_three_points(in *p0, in *p2, in *p1);
		IVP_DOUBLE det = surface_normal.dot_product(in *p0);

		qsum_surface += surface_normal.quad_length();
		sum_det += det;
		sum_mass.add_multiple(in *p0, det * 0.25f);
		sum_mass.add_multiple(in *p1, det * 0.25f);
		sum_mass.add_multiple(in *p2, det * 0.25f);
	}

	public void integrate_ledge(IVP_Compact_Ledge* ledge)
	{
		IVP_Compact_Triangle* tri;
		int t;
		for (t = 0, tri = ledge->get_first_triangle();
			t < ledge->get_n_triangles();
			t++, tri = tri->get_next_tri())
		{
			integrate_triangle(ledge, tri);
		}
	}

	public void integrate_ledges(IVP_U_BigVector_Ptr<IVP_Compact_Ledge> v_ledges)
	{
		for (int l = v_ledges.len() - 1; l >= 0; l--)
		{
			IVP_Compact_Ledge* ledge = v_ledges.element_at(l);
			integrate_ledge(ledge);
		}
	}
}

internal static unsafe class ivp_rot_inertia_solver_cxx
{
	public static IVP_RETURN_TYPE localCalcMassCenterAndRotInertia(
		IVP_U_BigVector_Ptr<IVP_Compact_Ledge> all_ledges,
		ref IVP_U_Point mass_center_out,
		ref IVP_U_Point rotation_inertia_out)
	{
		IVP_U_Matrix transform = default;
		transform.init();

		IVP_Compact_Ledge_Find_Mass_Center fmc = new IVP_Compact_Ledge_Find_Mass_Center();
		fmc.integrate_ledges(all_ledges);

		IVP_DOUBLE surface = IVP_Inline_Math.sqrtd(fmc.qsum_surface);
		if (fmc.sum_det > surface * surface * surface * 1e-9f)
		{
			transform.init();
			transform.vv = fmc.get_mass_center();
			mass_center_out.set(in transform.get_position());

			IVP_DOUBLE volume = default;
			IVP_U_Point rot_inertia_2d = default;
			IVP_U_Point check_center = default;
			IVP_Rot_Inertia_Solver.find_center_given_xyz(all_ledges, 0, 1, 2, in transform, ref check_center.k[0], ref volume, ref rot_inertia_2d.k[0]);
			IVP_Rot_Inertia_Solver.find_center_given_xyz(all_ledges, 1, 2, 0, in transform, ref check_center.k[1], ref volume, ref rot_inertia_2d.k[1]);
			IVP_Rot_Inertia_Solver.find_center_given_xyz(all_ledges, 2, 0, 1, in transform, ref check_center.k[2], ref volume, ref rot_inertia_2d.k[2]);

			{
				IVP_DOUBLE a = rot_inertia_2d.k[0];
				IVP_DOUBLE b = rot_inertia_2d.k[1];
				IVP_DOUBLE c = rot_inertia_2d.k[2];
				a *= a; b *= b; c *= c;
				IVP_DOUBLE sa = IVP_Fast_Math.sqrt(b + c);
				IVP_DOUBLE sb = IVP_Fast_Math.sqrt(a + c);
				IVP_DOUBLE sc = IVP_Fast_Math.sqrt(a + b);
				rotation_inertia_out.set(sa, sb, sc);
			}
			return IVP_OK;
		}
		else
		{
			IVP_DOUBLE radius;
			IVP_U_Point min_extents = default, max_extents = default;

			IVP_Compact_Ledge_Solver.calc_bounding_box(all_ledges.element_at(0), ref min_extents, ref max_extents);
			for (int l = all_ledges.len() - 1; l > 0; l--)
			{
				IVP_U_Point mi = default, ma = default;
				IVP_Compact_Ledge* ledge = all_ledges.element_at(l);
				IVP_Compact_Ledge_Solver.calc_bounding_box(ledge, ref mi, ref ma);
				min_extents.line_min(in mi);
				max_extents.line_max(in ma);
			}
			mass_center_out.set_interpolate(in min_extents, in max_extents, 0.5f);
			radius = 0.5f * IVP_Inline_Math.sqrtd(min_extents.quad_distance_to(in max_extents));
			IVP_DOUBLE estimate_inertia = radius * radius * 0.5f;
			rotation_inertia_out.set(estimate_inertia, estimate_inertia, estimate_inertia);
			return IVP_FAULT;
		}
	}
}

public static unsafe partial class IVP_Rot_Inertia_Solver
{
	public static void find_center_given_xyz(IVP_U_BigVector_Ptr<IVP_Compact_Ledge> v_ledges,
		int x, int y, int z, in IVP_U_Matrix transform,
		ref IVP_DOUBLE center, ref IVP_DOUBLE mass, ref IVP_DOUBLE inertia)
	{
		IVP_Compact_Ledge_Mass_Center_Solver solver = new IVP_Compact_Ledge_Mass_Center_Solver(in transform);
		for (int l = v_ledges.len() - 1; l >= 0; l--)
		{
			IVP_Compact_Ledge* ledge = v_ledges.element_at(l);
			IVP_Compact_Triangle* tri;
			int t;
			for (t = 0, tri = ledge->get_first_triangle();
				t < ledge->get_n_triangles();
				t++, tri = tri->get_next_tri())
			{
				solver.integrate_triangle(ledge, tri, x, y, z);
			}
		}
		if (solver.msum < P_DOUBLE_EPS)
		{
			mass = 0.0f;
			center = 0.0f;
			inertia = 1.0f;
		}
		else
		{
			center = solver.mzsum / solver.msum;
			mass = solver.msum;
			inertia = solver.mzzsum / solver.msum;
		}
	}

	public static IVP_RETURN_TYPE calc_mass_center_and_rotation_inertia(
		IVP_Compact_Surface* c_surface_in,
		ref IVP_U_Point mass_center_out,
		ref IVP_U_Point rotation_inertia_out)
	{
		IVP_U_BigVector_Ptr<IVP_Compact_Ledge> all_ledges = new IVP_U_BigVector_Ptr<IVP_Compact_Ledge>(128);
		IVP_Compact_Ledge_Solver.get_all_ledges(c_surface_in, all_ledges);

		return localCalcMassCenterAndRotInertia(all_ledges, ref mass_center_out, ref rotation_inertia_out);
	}
}
