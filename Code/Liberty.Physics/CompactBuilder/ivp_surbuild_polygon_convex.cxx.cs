using System.Runtime.InteropServices;

namespace Liberty.Physics;

public unsafe partial class IVP_SurfaceBuilder_Polygon_Convex
{
	protected IVP_SurfaceBuilder_Polygon_Convex(IVP_Template_Polygon templ)
	{
		this.poly_point_hash = new IVP_point_hash(8);
		this.tetras = new IVP_Object_Polygon_Tetra(templ);
		this.tetras.template_polygon = templ;
		this.c_ledge = null;
		this.init_surface_manager_polygon();
	}

	protected IVP_SurfaceBuilder_Polygon_Convex(IVP_Template_Ledge_Polygon_Soup templ_ledge)
	{
		this.tetras = null;
		this.c_ledge = null;
		this.poly_point_hash = new IVP_point_hash(8);

		if (templ_ledge == null) return;

		int templ_tri = 0;
		IVP_U_Vector<IVP_Triangle> tri_vec = new IVP_U_Vector<IVP_Triangle>();
		IVP_U_Vector<IVP_Poly_Surface> sur_vec = new IVP_U_Vector<IVP_Poly_Surface>();
		for (int i = 0; i < 1 ; i++, templ_tri++)
		{

			IVP_Poly_Point[] new_point = new IVP_Poly_Point[3];
			for (int j = 0; j < 3; j++)
			{
				IVP_Poly_Point new_point_static = new IVP_Poly_Point();
				new_point_static.base_point.set(in templ_ledge.templ_triangles_array[templ_tri].tri_points[j]);

				if ((new_point[j] = poly_point_hash.find_point(new_point_static)) == null)
				{
					new_point[j] = new IVP_Poly_Point();
					new_point[j].base_point.set(in new_point_static.base_point);
					poly_point_hash.add_point(new_point[j]);
				}
			}

			IVP_Triangle double_tri = IVP_Object_Polygon_Tetra.generate_double_triangle(new_point[0], new_point[1], new_point[2]);

			double_tri.pierced_triangle = double_tri.other_side;
			double_tri.other_side.pierced_triangle = double_tri;
			IVP_Poly_Surface ivp_sur = new IVP_Poly_Surface();
			ivp_sur.tetras = null;

			double_tri.ivp_surface = ivp_sur;
			double_tri.other_side.ivp_surface = ivp_sur;

			tri_vec.add(double_tri);
			tri_vec.add(double_tri.other_side);
			sur_vec.add(ivp_sur);
		}

		byte* mem;
		{
			IVP_Compact_Ledge_Generator ledge_gen = new IVP_Compact_Ledge_Generator();

			int size = ledge_gen.prepare_compact_ledge(tri_vec);

			mem = (byte*)ivp_malloc_aligned(size, 16);
			NativeMemory.Clear(mem, (nuint)size);
			ledge_gen.generate_compact_ledge(mem);
			ledge_gen.Delete();
		}
		{
			sur_vec.clear();
			tri_vec.clear();
		}

		this.c_ledge = (IVP_Compact_Ledge*)mem;

		return;
	}

	protected void init_surface_manager_polygon()
	{
		tetras.points_to_edge_hash = new IVP_Hash(500, 2 * sizeof(int), 0);
		string error = this.tetras.make_triangles();
		this.tetras.points_to_edge_hash = null;

		if (error != null)
		{
			this.tetras = null;
			this.c_ledge = null;
			return;
		}

		IVP_Triangle tri;
		for (tri = this.tetras.triangles.first; tri != null; tri = tri.next)
		{
			tri.calc_hesse();
		}
		this.tetras.insert_pierce_info();

		byte* mem;
		{
			IVP_U_Vector<IVP_Triangle> tri_vec = new IVP_U_Vector<IVP_Triangle>();
			this.fill_list_with_all_triangles(tri_vec);
			{
				IVP_Compact_Ledge_Generator ledge_gen = new IVP_Compact_Ledge_Generator();

				int size = ledge_gen.prepare_compact_ledge(tri_vec);

				mem = (byte*)ivp_malloc_aligned(size, 16);
				ledge_gen.generate_compact_ledge(mem);
				ledge_gen.Delete();
			}
		}

		this.c_ledge = (IVP_Compact_Ledge*)mem;
	}

	protected void fill_list_with_all_triangles(IVP_U_Vector<IVP_Triangle> tri_vec)
	{
		IVP_Triangle tri;
		for (tri = this.tetras.triangles.first; tri != null; tri = tri.next)
		{
			if (tri.flags.is_hidden != 0) continue;
			tri_vec.add(tri);
		}
	}

	internal static IVP_Compact_Ledge* convert_template_to_ledge(IVP_Template_Polygon templat)
	{
		if (templat == null) return (null);

		IVP_SurfaceBuilder_Polygon_Convex surman = new IVP_SurfaceBuilder_Polygon_Convex(templat);
		IVP_Compact_Ledge* res = surman.get_and_remove_compact_ledge();

		return (res);
	}

	internal static IVP_Compact_Ledge* convert_templateledgepolygonsoup_to_ledge(IVP_Template_Ledge_Polygon_Soup templat)
	{
		if (templat == null) return (null);

		IVP_SurfaceBuilder_Polygon_Convex surface_builder = new IVP_SurfaceBuilder_Polygon_Convex(templat);
		IVP_Compact_Ledge* compact_ledge = surface_builder.get_and_remove_compact_ledge();
		return (compact_ledge);
	}
}
