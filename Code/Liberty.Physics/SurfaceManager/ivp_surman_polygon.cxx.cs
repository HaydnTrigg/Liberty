namespace Liberty.Physics;

internal unsafe struct IVP_SurfaceManager_Polygon_Solver
{
	public IVP_DOUBLE visitor_bb_min_x;
	public IVP_DOUBLE visitor_bb_min_y;
	public IVP_DOUBLE visitor_bb_min_z;
	public IVP_DOUBLE visitor_bb_max_x;
	public IVP_DOUBLE visitor_bb_max_y;
	public IVP_DOUBLE visitor_bb_max_z;
	public int traversion_depth;
	public int max_traversion_depth;

	public void traverse_cluster(IVP_Compact_Ledgetree_Node* node,
		in IVP_U_Point visitor_position_object_space,
		IVP_DOUBLE radius,
		IVP_U_BigVector_Ptr<IVP_Compact_Ledge> resulting_ledges)
	{
		const IVP_DOUBLE work = IVP_COMPACT_BOUNDINGBOX_STEP_SIZE;

		IVP_U_Point dist_vec = default;
		IVP_U_Float_Point center = default; center.set(node->center.k);

		dist_vec.subtract(in center, in visitor_position_object_space);
		IVP_DOUBLE check_dist = radius + node->radius;

		if (dist_vec.quad_length() > check_dist * check_dist)
		{
			return;
		}

		IVP_FLOAT work2 = work * node->radius;

		if (IVP_Inline_Math.fabsd(dist_vec.k[0]) >= (node->box_sizes[0] * work2 + radius))
		{
			return;
		}
		if (IVP_Inline_Math.fabsd(dist_vec.k[1]) >= (node->box_sizes[1] * work2 + radius))
		{
			return;
		}
		if (IVP_Inline_Math.fabsd(dist_vec.k[2]) >= (node->box_sizes[2] * work2 + radius))
		{
			return;
		}

		IVP_Compact_Ledge* hull = node->get_compact_hull();
		if (hull != null)
		{
			resulting_ledges.add(hull);
			return;
		}

		if (node->is_terminal() != IVP_FALSE)
		{
			IVP_Compact_Ledge* ledge = node->get_compact_ledge();
			if (ledge->get_n_triangles() == 2)
			{
				IVP_Compact_Triangle* triangle = ledge->get_first_triangle();
				IVP_DOUBLE qdist = IVP_Compact_Ledge_Solver.calc_qlen_PF_F_space(ledge, triangle, in visitor_position_object_space);
				if (qdist > radius * radius)
				{
					return;
				}
			}
			resulting_ledges.add(ledge);
			return;
		}
		traverse_cluster(node->left_son(), in visitor_position_object_space, radius, resulting_ledges);
		traverse_cluster(node->right_son(), in visitor_position_object_space, radius, resulting_ledges);

		return;
	}
}

public unsafe partial class IVP_SurfaceManager_Polygon
{
	public override void insert_all_ledges_hitting_ray(IVP_Ray_Solver ray_solver, IVP_Real_Object @object)
	{
		IVP_Ray_Solver_Os ray_solver_os = new IVP_Ray_Solver_Os(ray_solver, @object);
		IVP_Compact_Surface* cs = this.get_compact_surface();
		ray_solver_os.check_ray_against_compact_surface_os(cs);
	}

	public override void get_all_ledges_within_radius(in IVP_U_Point visitor_position_object_space, IVP_DOUBLE radius,
		IVP_Compact_Ledge* root_ledge, IVP_Real_Object other_object, IVP_Compact_Ledge* other_reference_ledge,
		IVP_U_BigVector_Ptr<IVP_Compact_Ledge> resulting_ledges)
	{
		IVP_SurfaceManager_Polygon_Solver sps = default;
		sps.visitor_bb_max_x = visitor_position_object_space.k[0] + radius;
		sps.visitor_bb_max_y = visitor_position_object_space.k[1] + radius;
		sps.visitor_bb_max_z = visitor_position_object_space.k[2] + radius;
		sps.visitor_bb_min_x = visitor_position_object_space.k[0] - radius;
		sps.visitor_bb_min_y = visitor_position_object_space.k[1] - radius;
		sps.visitor_bb_min_z = visitor_position_object_space.k[2] - radius;
		sps.traversion_depth = 0;
		sps.max_traversion_depth = 0;
		if (root_ledge == null)
		{
			IVP_Compact_Ledgetree_Node* root_node = compact_surface->get_compact_ledge_tree_root();
			sps.traverse_cluster(root_node, in visitor_position_object_space, radius, resulting_ledges);
		}
		else
		{
			IVP_Compact_Ledgetree_Node* root_node = root_ledge->get_ledgetree_node();
			sps.traverse_cluster(root_node->left_son(), in visitor_position_object_space, radius, resulting_ledges);
			sps.traverse_cluster(root_node->right_son(), in visitor_position_object_space, radius, resulting_ledges);
		}
		return;
	}

	public override void get_all_terminal_ledges(IVP_U_BigVector_Ptr<IVP_Compact_Ledge> resulting_ledges)
	{
		IVP_Compact_Ledge_Solver.get_all_ledges(compact_surface, resulting_ledges);
	}

	public override void get_mass_center(ref IVP_U_Float_Point mass_center_out)
	{
		mass_center_out.set(compact_surface->mass_center.k);
	}

	public override void get_rotation_inertia(ref IVP_U_Float_Point rotation_inertia_out)
	{
		rotation_inertia_out.set(compact_surface->rotation_inertia.k);
	}

	public override void get_radius_and_radius_dev_to_given_center(in IVP_U_Float_Point center, ref IVP_FLOAT radius, ref IVP_FLOAT radius_deviation)
	{
		IVP_U_Float_Point mass_center = default;
		mass_center.set(compact_surface->mass_center.k);

		IVP_DOUBLE center_shift = mass_center.quad_distance_to(in center);
		center_shift = IVP_Inline_Math.sqrtd(center_shift);
		radius = compact_surface->upper_limit_radius + center_shift;
		radius_deviation = compact_surface->max_factor_surface_deviation * IVP_COMPACT_SURFACE_DEVIATION_STEP_SIZE *
			compact_surface->upper_limit_radius + center_shift;
	}

	public override IVP_Compact_Ledge* get_single_convex()
	{
		IVP_Compact_Ledgetree_Node* root = compact_surface->get_compact_ledge_tree_root();
		if (root->is_terminal() != IVP_FALSE) return root->get_compact_ledge();
		return root->get_compact_hull();
	}

	public override IVP_SURMAN_TYPE get_type()
	{
		return IVP_SURMAN_POLYGON;
	}

	public override void add_reference_to_ledge(IVP_Compact_Ledge* ledge)
	{
		return;
	}

	public override void remove_reference_to_ledge(IVP_Compact_Ledge* ledge)
	{
		return;
	}
}
