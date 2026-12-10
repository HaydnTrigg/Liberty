using System.Runtime.InteropServices;

namespace Liberty.Physics;

public class IVV_Sphere
{
	public int number;
	public IVP_U_Point center;
	public IVP_DOUBLE radius;
	public IVP_Array3<byte> box_sizes;

	public unsafe IVP_Compact_Ledge* compact_ledge;
	public IVV_Sphere child_1, child_2;

	public IVV_Sphere()
	{
	}
}

public struct IVV_Sphere_Cluster
{
	public ushort previous, next;
	public IVV_Sphere sphere;
}

public unsafe partial class IVP_SurfaceBuilder_Ledge_Soup
{
	public IVP_SurfaceBuilder_Ledge_Soup()
	{
		this.smallest_radius = 0;
		this.compact_surface = null;

		this.extents_min.set(1000000.0f, 1000000.0f, 1000000.0f);
		this.extents_max.set(-1000000.0f, -1000000.0f, -1000000.0f);

		return;
	}

	public void insert_ledge(IVP_Compact_Ledge* c_ledge)
	{
		if (c_ledge == null)
		{
			if (ivp_debugmanager.is_debug_enabled(IVP_DM_SURBUILD_LEDGESOUP) != IVP_FALSE)
			{
				ivp_debugmanager.dprint(IVP_DM_SURBUILD_LEDGESOUP, "warning: tried to add NULL ledge in IVP_SurfaceBuilder_Ledge_Soup::insert_ledge()\n");
			}
			return;
		}
		this.c_ledge_vec.add(c_ledge);
	}

	public IVP_Compact_Surface* compile(IVP_Template_Surbuild_LedgeSoup templ = null)
	{
		IVP_Template_Surbuild_LedgeSoup t2 = new IVP_Template_Surbuild_LedgeSoup();
		if (templ == null) templ = t2;
		this.parameters = templ;

		if (this.c_ledge_vec.len() == 0) return null;

		this.ledges_to_boxes_and_spheres();

		this.cluster_spheres_topdown_mediancut(1.0f);

		if (templ.build_root_convex_hull != IVP_FALSE && c_ledge_vec.len() > 1)
		{
			this.build_root_convex_hull();
		}

		this.allocate_compact_surface();
		this.create_compact_ledgetree();
		this.insert_radius_in_compact_surface();

		this.cleanup();

		IVP_Compact_Surface* res = compact_surface;

		if (this.number_of_terminal_spheres > 1 && parameters.link_to_input_compact_ledges == IVP_FALSE)
		{
			if (parameters.merge_points == IVP_SLMP_MERGE_AND_REALLOCATE)
			{
				res = (IVP_Compact_Surface*)ivp_malloc_aligned(compact_surface->byte_size, 16);
				NativeMemory.Copy(this.compact_surface, res, (nuint)compact_surface->byte_size);
				ivp_free_aligned(compact_surface);
			}
		}
		compact_surface = null;

		return res;
	}

	protected void add_ledge_tree_to_convex_hull(IVP_Compact_Recursive cr, IVV_Sphere node)
	{
		if (node == null) return;
		if (node.compact_ledge != null)
		{
			cr.add_compact_ledge(node.compact_ledge);
			return;
		}
		if (node.child_1 != null) add_ledge_tree_to_convex_hull(cr, node.child_1);
		if (node.child_2 != null) add_ledge_tree_to_convex_hull(cr, node.child_2);
	}

	protected void build_root_convex_hull()
	{
		IVV_Sphere node = this.spheres_cluster[this.spheres_cluster[0].next].sphere;

		IVP_Compact_Recursive cr = new IVP_Compact_Recursive();
		add_ledge_tree_to_convex_hull(cr, node);

		IVP_Compact_Ledge* hull = cr.compile();
		c_ledge_vec.add(hull);
		node.compact_ledge = hull;
		rec_spheres.add(node);
	}

	protected void cleanup()
	{
		this.terminal_spheres.clear();
		this.all_spheres.clear();
		this.spheres_cluster = null;
		return;
	}

	protected void ledges_to_boxes_and_spheres()
	{

		IVP_DOUBLE dimension_steps = IVP_COMPACT_BOUNDINGBOX_STEP_SIZE;

		IVV_Sphere sphere;

		int n_ledges = this.c_ledge_vec.len();
		this.number_of_terminal_spheres = n_ledges;

		this.spheres_cluster = new IVV_Sphere_Cluster[this.number_of_terminal_spheres + 1];

		this.spheres_cluster[0].next = 1;
		int n = 1;
		int ledge_cnt;

		for (ledge_cnt = 0; ledge_cnt < n_ledges; ledge_cnt++)
		{
			IVP_Compact_Ledge* compact_ledge = this.c_ledge_vec.element_at(ledge_cnt);

			sphere = new IVV_Sphere();
			this.all_spheres.add(sphere);

			IVP_U_Point min = default, max = default, rad = default;
			IVP_Compact_Ledge_Solver.calc_bounding_box(compact_ledge, ref min, ref max);

			sphere.center.set_interpolate(in max, in min, 0.5f);
			rad.subtract(in max, in sphere.center);
			sphere.radius = rad.real_length();

			if (sphere.center.k[0] - sphere.radius < this.extents_min.k[0]) this.extents_min.k[0] = sphere.center.k[0] - sphere.radius;
			if (sphere.center.k[0] + sphere.radius > this.extents_max.k[0]) this.extents_max.k[0] = sphere.center.k[0] + sphere.radius;
			if (sphere.center.k[1] - sphere.radius < this.extents_min.k[1]) this.extents_min.k[1] = sphere.center.k[1] - sphere.radius;
			if (sphere.center.k[1] + sphere.radius > this.extents_max.k[1]) this.extents_max.k[1] = sphere.center.k[1] + sphere.radius;
			if (sphere.center.k[2] - sphere.radius < this.extents_min.k[2]) this.extents_min.k[2] = sphere.center.k[2] - sphere.radius;
			if (sphere.center.k[2] + sphere.radius > this.extents_max.k[2]) this.extents_max.k[2] = sphere.center.k[2] + sphere.radius;

			IVP_DOUBLE work = sphere.radius * dimension_steps;
			sphere.box_sizes[0] = (byte)(ToInt((max.k[0] - sphere.center.k[0]) / work) + 1);
			sphere.box_sizes[1] = (byte)(ToInt((max.k[1] - sphere.center.k[1]) / work) + 1);
			sphere.box_sizes[2] = (byte)(ToInt((max.k[2] - sphere.center.k[2]) / work) + 1);

			sphere.compact_ledge = compact_ledge;
			sphere.child_1 = null;
			sphere.child_2 = null;
			sphere.number = n;

			this.spheres_cluster[n].previous = (ushort)(n - 1);
			this.spheres_cluster[n].next = (ushort)(n + 1);
			this.spheres_cluster[n].sphere = sphere;

			if (this.smallest_radius == 0)
			{
				this.smallest_radius = sphere.radius;
			}
			else if (sphere.radius < this.smallest_radius)
			{
				this.smallest_radius = sphere.radius;
			}

			this.terminal_spheres.add(sphere);

			n++;
		}

		this.spheres_cluster[n - 1].next = 0;

		return;
	}

	protected void cluster_spheres_topdown_mediancut(IVP_DOUBLE threshold_increase)
	{
		IVP_U_Vector<IVV_Sphere> terminals = new IVP_U_Vector<IVV_Sphere>();

		for (int next_sphere = this.spheres_cluster[0].next; next_sphere != 0; next_sphere = this.spheres_cluster[next_sphere].next)
		{
			terminals.add(this.spheres_cluster[next_sphere].sphere);
		}

		this.number_of_nodes = this.number_of_terminal_spheres;

		this.spheres_cluster[this.spheres_cluster[0].next].sphere = this.cluster_spheres_topdown_mediancut_recursively(terminals);

		return;
	}

	protected void calculate_boundingbox(IVP_U_Vector<IVV_Sphere> terminals, ref IVP_U_Float_Point ext_min, ref IVP_U_Float_Point ext_max)
	{
		IVP_DOUBLE dimension_steps = IVP_COMPACT_BOUNDINGBOX_STEP_SIZE;

		ext_min.set(1000000.0f, 1000000.0f, 1000000.0f);
		ext_max.set(-1000000.0f, -1000000.0f, -1000000.0f);

		for (int x = 0; x < terminals.len(); x++)
		{
			IVV_Sphere sphere = terminals.element_at(x);

			IVP_DOUBLE work = dimension_steps * sphere.radius;

			IVP_Array3<IVP_DOUBLE> min = default, max = default;
			min[0] = sphere.center.k[0] - (sphere.box_sizes[0] * work);
			min[1] = sphere.center.k[1] - (sphere.box_sizes[1] * work);
			min[2] = sphere.center.k[2] - (sphere.box_sizes[2] * work);
			max[0] = sphere.center.k[0] + (sphere.box_sizes[0] * work);
			max[1] = sphere.center.k[1] + (sphere.box_sizes[1] * work);
			max[2] = sphere.center.k[2] + (sphere.box_sizes[2] * work);

			if (min[0] < ext_min.k[0]) ext_min.k[0] = min[0];
			if (max[0] > ext_max.k[0]) ext_max.k[0] = max[0];
			if (min[1] < ext_min.k[1]) ext_min.k[1] = min[1];
			if (max[1] > ext_max.k[1]) ext_max.k[1] = max[1];
			if (min[2] < ext_min.k[2]) ext_min.k[2] = min[2];
			if (max[2] > ext_max.k[2]) ext_max.k[2] = max[2];
		}

		return;
	}

	protected IVV_Sphere cluster_spheres_topdown_mediancut_recursively(IVP_U_Vector<IVV_Sphere> terminals)
	{

		if (terminals.len() == 1) return (terminals.element_at(0));

		this.calculate_boundingbox(terminals, ref this.extents_min, ref this.extents_max);

		IVP_DOUBLE dimension_steps = IVP_COMPACT_BOUNDINGBOX_STEP_SIZE;
		IVP_U_Point rad = default;
		IVP_U_Point new_center = default;
		IVP_DOUBLE new_radius;
		new_center.set_interpolate(in this.extents_max, in this.extents_min, 0.5f);
		rad.subtract(in this.extents_max, in new_center);
		new_radius = rad.real_length();
		IVP_DOUBLE work = new_radius * dimension_steps;

		IVV_Sphere new_sphere = new IVV_Sphere();
		this.all_spheres.add(new_sphere);
		new_sphere.number = 0;
		new_sphere.radius = new_radius;
		new_sphere.center = new_center;
		new_sphere.compact_ledge = null;
		new_sphere.box_sizes[0] = (byte)(ToInt((this.extents_max.k[0] - new_center.k[0]) / work) + 1);
		new_sphere.box_sizes[1] = (byte)(ToInt((this.extents_max.k[1] - new_center.k[1]) / work) + 1);
		new_sphere.box_sizes[2] = (byte)(ToInt((this.extents_max.k[2] - new_center.k[2]) / work) + 1);

		if (terminals.len() == 2)
		{
			IVP_U_Vector<IVV_Sphere> lefthand_terminals2 = new IVP_U_Vector<IVV_Sphere>(), righthand_terminals2 = new IVP_U_Vector<IVV_Sphere>();
			lefthand_terminals2.add(terminals.element_at(0));
			righthand_terminals2.add(terminals.element_at(1));
			new_sphere.child_1 = this.cluster_spheres_topdown_mediancut_recursively(lefthand_terminals2);
			new_sphere.child_2 = this.cluster_spheres_topdown_mediancut_recursively(righthand_terminals2);

			this.number_of_nodes++;

			return (new_sphere);
		}

		IVP_Array3<IVP_DOUBLE> exts = default;
		exts[0] = this.extents_max.k[0] - this.extents_min.k[0];
		exts[1] = this.extents_max.k[1] - this.extents_min.k[1];
		exts[2] = this.extents_max.k[2] - this.extents_min.k[2];

		IVP_U_Vector<IVV_Sphere>[] lefthand_terminals = new IVP_U_Vector<IVV_Sphere>[3], righthand_terminals = new IVP_U_Vector<IVV_Sphere>[3];
		lefthand_terminals[0] = new IVP_U_Vector<IVV_Sphere>(terminals.len());
		lefthand_terminals[1] = new IVP_U_Vector<IVV_Sphere>(terminals.len());
		lefthand_terminals[2] = new IVP_U_Vector<IVV_Sphere>(terminals.len());
		righthand_terminals[0] = new IVP_U_Vector<IVV_Sphere>(terminals.len());
		righthand_terminals[1] = new IVP_U_Vector<IVV_Sphere>(terminals.len());
		righthand_terminals[2] = new IVP_U_Vector<IVV_Sphere>(terminals.len());

		IVP_Array3<IVP_FLOAT> difference_in_boundingbox_volumes = default;

		for (int axis = 0; axis < 3; axis++)
		{
			IVP_DOUBLE median = 0.0f;

			for (int median_average = 0; median_average < terminals.len(); median_average++)
			{
				median += terminals.element_at(median_average).center.k[axis];
			}

			median /= terminals.len();

			IVP_BOOL toggle = IVP_TRUE;

			for (int x = 0; x < terminals.len(); x++)
			{
				IVV_Sphere terminal_sphere = terminals.element_at(x);

				if (terminal_sphere.center.k[axis] < (median - P_FLOAT_RES))
				{
					lefthand_terminals[axis].add(terminal_sphere);
				}
				else if (terminal_sphere.center.k[axis] > (median + P_FLOAT_RES))
				{
					righthand_terminals[axis].add(terminal_sphere);
				}
				else
				{
					IVV_Sphere reference_sphere;

					if (x == terminals.len() - 1)
					{
						reference_sphere = terminals.element_at(x - 1);
					}
					else
					{
						reference_sphere = terminals.element_at(x + 1);
					}

					if (reference_sphere.center.k[axis] < (median - P_FLOAT_RES))
					{
						righthand_terminals[axis].add(terminal_sphere);
						continue;
					}

					if (reference_sphere.center.k[axis] > (median + P_FLOAT_RES))
					{
						lefthand_terminals[axis].add(terminal_sphere);
						continue;
					}

					{
						if (lefthand_terminals[axis].len() == 0)
						{
							lefthand_terminals[axis].add(terminal_sphere);
							continue;
						}

						if (righthand_terminals[axis].len() == 0)
						{
							righthand_terminals[axis].add(terminal_sphere);
							continue;
						}

						if (toggle != IVP_FALSE)
						{
							lefthand_terminals[axis].add(terminal_sphere);
							toggle = IVP_FALSE;
						}
						else
						{
							righthand_terminals[axis].add(terminal_sphere);
							toggle = IVP_TRUE;
						}
					}
				}
			}

			IVP_Array2<IVP_U_Float_Point> min = default, max = default;
			this.calculate_boundingbox(lefthand_terminals[axis], ref min[0], ref max[0]);
			this.calculate_boundingbox(righthand_terminals[axis], ref min[1], ref max[1]);

			IVP_U_Float_Point dim1 = new IVP_U_Float_Point(IVP_Inline_Math.fabsd(max[0].k[0] - min[0].k[0]), IVP_Inline_Math.fabsd(max[0].k[1] - min[0].k[1]), IVP_Inline_Math.fabsd(max[0].k[2] - min[0].k[2]));
			IVP_U_Float_Point dim2 = new IVP_U_Float_Point(IVP_Inline_Math.fabsd(max[1].k[0] - min[1].k[0]), IVP_Inline_Math.fabsd(max[1].k[1] - min[1].k[1]), IVP_Inline_Math.fabsd(max[1].k[2] - min[1].k[2]));
			IVP_FLOAT volume1 = dim1.k[0] * dim1.k[1] * dim1.k[2];
			IVP_FLOAT volume2 = dim2.k[0] * dim2.k[1] * dim2.k[2];
			difference_in_boundingbox_volumes[axis] = volume2 + volume1;
		}

		int chosen_axis = 0;
		{
			IVP_DOUBLE max_diff = P_DOUBLE_MAX;

			for (int i = 0; i < 3; i++)
			{
				if (difference_in_boundingbox_volumes[i] < max_diff)
				{
					if ((lefthand_terminals[i].len() != 0) && (righthand_terminals[i].len() != 0))
						chosen_axis = i;

					max_diff = difference_in_boundingbox_volumes[i];
				}
			}
		}

		new_sphere.child_1 = this.cluster_spheres_topdown_mediancut_recursively(lefthand_terminals[chosen_axis]);
		new_sphere.child_2 = this.cluster_spheres_topdown_mediancut_recursively(righthand_terminals[chosen_axis]);

		this.number_of_nodes++;

		return (new_sphere);
	}

	protected IVP_Compact_Surface* allocate_compact_surface()
	{
		int cs_header_size = sizeof(IVP_Compact_Surface);

		int cs_estimated_ledglelist_size = 0;
		int number_of_triangles_compiled = 0;
		int number_of_ledges_compiled = 0;

		if (parameters.link_to_input_compact_ledges == IVP_FALSE)
		{
			for (int i = 0; i < this.terminal_spheres.len(); i++)
			{
				IVV_Sphere sphere = this.terminal_spheres.element_at(i);
				IVP_Compact_Ledge* source = sphere.compact_ledge;
				int ledge_size = source->get_size();
				cs_estimated_ledglelist_size += ledge_size;
				number_of_triangles_compiled += source->get_n_triangles();
				number_of_ledges_compiled++;
			}
		}

		for (int j = 0; j < this.rec_spheres.len(); j++)
		{
			IVV_Sphere sphere = this.rec_spheres.element_at(j);
			IVP_Compact_Ledge* source = sphere.compact_ledge;
			int ledge_size = source->get_size();
			cs_estimated_ledglelist_size += ledge_size;
			number_of_triangles_compiled += source->get_n_triangles();
			number_of_ledges_compiled++;
		}

		int cs_ledgetree_size = this.number_of_nodes * sizeof(IVP_Compact_Ledgetree_Node);
		int cs_size = cs_header_size + cs_estimated_ledglelist_size + cs_ledgetree_size;

		cs_size = (cs_size + 15) & ~0xf;

		this.compact_surface = (IVP_Compact_Surface*)ivp_malloc_aligned(cs_size * sizeof(byte), 16);
		if (this.compact_surface == null)
		{
			return (null);
		}
		if (number_of_ledges_compiled > 1 && parameters.link_to_input_compact_ledges == IVP_FALSE)
		{
			if (parameters.merge_points == IVP_SLMP_MERGE_AND_REALLOCATE ||
				parameters.merge_points == IVP_SLMP_MERGE_NO_REALLOCATE)
			{
				int a = number_of_triangles_compiled; int b = 2;
				while (a != 0) { a = a >> 1; b = b << 1; }
				this.point_hash = new IVP_I_FPoint_VHash(b);
				this.first_poly_point = (IVP_Compact_Poly_Point*)((byte*)this.compact_surface + cs_header_size +
					number_of_triangles_compiled * sizeof(IVP_Compact_Triangle) + number_of_ledges_compiled * sizeof(IVP_Compact_Ledge));
			}
		}
		else
		{
			this.first_poly_point = null;
			this.point_hash = null;
		}

		n_poly_points_allocated = 0;
		{
			this.first_compact_ledge = (IVP_Compact_Ledge*)((byte*)this.compact_surface + cs_header_size);
			this.insert_compact_ledges();
		}
		int cs_ledglelist_size;
		if (this.point_hash != null)
		{
			this.point_hash = null;
			cs_ledglelist_size = number_of_triangles_compiled * sizeof(IVP_Compact_Triangle) +
				number_of_ledges_compiled * sizeof(IVP_Compact_Ledge) +
				n_poly_points_allocated * sizeof(IVP_Compact_Poly_Point);
		}
		else
		{
			cs_ledglelist_size = cs_estimated_ledglelist_size;
		}

		int cs_real_size = cs_header_size + cs_ledglelist_size + cs_ledgetree_size;
		this.compact_surface->byte_size = cs_real_size;
		this.compact_surface->offset_ledgetree_root = cs_header_size + cs_ledglelist_size;
		this.compact_surface->dummy[0] = 0;
		this.compact_surface->dummy[1] = 0;
		this.compact_surface->dummy[2] = 0;

		this.ledgetree_work =
			(IVP_Compact_Ledgetree_Node*)((byte*)this.compact_surface + this.compact_surface->offset_ledgetree_root);

		return (compact_surface);
	}

	protected int recompile_point_indizes_of_compact_ledge(IVP_Compact_Ledge* ledge_source, byte* dest)
	{
		if (point_hash == null)
		{
			NativeMemory.Copy(ledge_source, dest, (nuint)ledge_source->get_size());
			return ledge_source->get_size();
		}
		IVP_Compact_Ledge* dl = (IVP_Compact_Ledge*)dest;
		int size = sizeof(IVP_Compact_Ledge) + sizeof(IVP_Compact_Triangle) * ledge_source->get_n_triangles();
		NativeMemory.Copy(ledge_source, dest, (nuint)size);

		IVP_Compact_Triangle* tri = dl->get_first_triangle();
		IVP_Compact_Poly_Point* source_ledge_points = ledge_source->get_point_array();

		for (int t = dl->get_n_triangles() - 1; t >= 0; t--)
		{
			IVP_Compact_Edge* edge = tri->get_first_edge();
			for (int e = 0; e < 3; e++)
			{
				int pi = edge->get_start_point_index();
				IVP_Compact_Poly_Point* p_in = &source_ledge_points[pi];
				IVP_Compact_Poly_Point* p_out = point_hash.find_point(p_in);
				if (p_out != null)
				{
					edge->set_start_point_index((int)(p_out - first_poly_point));
				}
				else
				{
					edge->set_start_point_index(this.n_poly_points_allocated);
					p_out = &first_poly_point[n_poly_points_allocated++];
					*p_out = *p_in;
					point_hash.add_point(p_out);
				}
				edge++;
			}

			tri = tri->get_next_tri();
		}
		dl->set_offset_ledge_points((int)((byte*)first_poly_point - (byte*)dl));
		return size;
	}

	protected void insert_compact_ledges()
	{
		byte* dest = (byte*)this.first_compact_ledge;

		if (parameters.link_to_input_compact_ledges == IVP_FALSE)
		{
			for (int i = 0; i < this.terminal_spheres.len(); i++)
			{
				IVV_Sphere sphere = this.terminal_spheres.element_at(i);
				IVP_Compact_Ledge* source = sphere.compact_ledge;

				sphere.compact_ledge = (IVP_Compact_Ledge*)dest;
				int ledge_size = recompile_point_indizes_of_compact_ledge(source, dest);
				dest += ledge_size;

				if (parameters.free_input_compact_ledges == IVP_TRUE)
				{
					ivp_free_aligned(source);
				}
			}
		}
		for (int j = 0; j < this.rec_spheres.len(); j++)
		{
			IVV_Sphere sphere = this.rec_spheres.element_at(j);
			IVP_Compact_Ledge* source = sphere.compact_ledge;

			sphere.compact_ledge = (IVP_Compact_Ledge*)dest;

			int ledge_size = recompile_point_indizes_of_compact_ledge(source, dest);
			dest += ledge_size;

			ivp_free_aligned(source);
		}
		this.c_ledge_vec.clear();
		return;
	}

	protected IVP_Compact_Ledgetree_Node* build_ledgetree(IVV_Sphere node)
	{
		IVP_Compact_Ledgetree_Node* current_node = this.ledgetree_work;

		this.ledgetree_work++;

		current_node->center.set(node.center.k);
		current_node->radius = (IVP_FLOAT)(node.radius);

		for (int x = 0; x < IVP_CLT_N_DIRECTIONS; x++)
		{
			current_node->box_sizes[x] = node.box_sizes[x];
		}
		current_node->free_0 = 0;

		if (node.child_1 != null)
		{
			if (node.compact_ledge != null)
			{
				current_node->offset_compact_ledge = (int)((byte*)(node.compact_ledge) - (byte*)current_node);
				node.compact_ledge->ledgetree_node_offset = (int)((byte*)current_node - (byte*)node.compact_ledge);
				node.compact_ledge->has_chilren_flag = (uint)IVP_TRUE;
			}
			else
			{
				current_node->offset_compact_ledge = 0;
			}

			build_ledgetree(node.child_1);
			IVP_Compact_Ledgetree_Node* address_of_right_branch = build_ledgetree(node.child_2);

			current_node->offset_right_node = (int)((byte*)address_of_right_branch - (byte*)current_node);
		}
		else
		{
			node.compact_ledge->has_chilren_flag = (uint)IVP_FALSE;

			current_node->offset_compact_ledge = (int)((byte*)node.compact_ledge - (byte*)current_node);
			current_node->offset_right_node = 0;
		}

		return (current_node);
	}

	protected void insert_radius_in_compact_surface()
	{
		IVP_U_Point mass_center = default;
		IVP_U_Point rotation_inertia = default;
		IVP_Rot_Inertia_Solver.calc_mass_center_and_rotation_inertia(this.compact_surface, ref mass_center, ref rotation_inertia);

		IVP_DOUBLE mass_radius = default, mass_radius_dev = default;
		IVP_Compact_Ledge_Solver.calc_radius_to_given_center(this.compact_surface, in mass_center,
			ref mass_radius, ref mass_radius_dev);

		this.compact_surface->rotation_inertia.set(rotation_inertia.k);
		this.compact_surface->mass_center.set(mass_center.k);
		this.compact_surface->upper_limit_radius = (IVP_FLOAT)mass_radius;
		this.compact_surface->max_factor_surface_deviation = (uint)ToInt(1.0f + mass_radius_dev / (mass_radius * IVP_COMPACT_SURFACE_DEVIATION_STEP_SIZE));
	}

	protected IVP_RETURN_TYPE create_compact_ledgetree()
	{
		IVV_Sphere cluster_node = this.spheres_cluster[this.spheres_cluster[0].next].sphere;

		this.build_ledgetree(cluster_node);
		this.spheres_cluster[0].next = 0;

		return (IVP_OK);
	}
}
