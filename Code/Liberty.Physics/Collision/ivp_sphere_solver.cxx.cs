using static Liberty.Physics.ivp_sphere_solver_cxx;

namespace Liberty.Physics;

internal static unsafe class ivp_sphere_solver_cxx
{
	internal static bool AABB_overlaps_AABB_d(ref IVP_U_Float_Point rlb1,
		ref IVP_U_Float_Point pos1,
		ref IVP_U_Float_Point rlb2,
		ref IVP_U_Float_Point pos2)
	{
		if (IVP_Inline_Math.fabsd(pos1.k[0] - pos2.k[0]) > (rlb1.k[0] + rlb2.k[0]))
			return false;

		if (IVP_Inline_Math.fabsd(pos1.k[1] - pos2.k[1]) > (rlb1.k[1] + rlb2.k[1]))
			return false;

		if (IVP_Inline_Math.fabsd(pos1.k[2] - pos2.k[2]) > (rlb1.k[2] + rlb2.k[2]))
			return false;

		return true;
	}

	internal static IVP_BOOL sphere_overlaps_sphere_d(ref IVP_U_Point pos1,
		IVP_DOUBLE rad1,
		in IVP_U_Point pos2,
		IVP_FLOAT rad2)
	{
		IVP_U_Float_Point center_distance_vec = default;
		center_distance_vec.subtract(in pos1, in pos2);

		IVP_FLOAT center_distance = center_distance_vec.quad_length();

		if (center_distance > (rad1 + rad2) * (rad1 + rad2))
			return IVP_FALSE;
		else
			return IVP_TRUE;
	}

	internal static IVP_BOOL found_valid_sphere_node = IVP_FALSE;

	internal static void sphere_against_ledgetree_node(IVP_Compact_Ledgetree_Node* cln, ref IVP_U_Point query_pos, IVP_DOUBLE query_rad, int current_depth, int max_depth)
	{
		IVP_U_Point node_pos = new IVP_U_Point(cln->center.k[0], cln->center.k[1], cln->center.k[2]);
		IVP_FLOAT node_rad = cln->radius;

		if (sphere_overlaps_sphere_d(ref query_pos, query_rad, in node_pos, node_rad) != IVP_FALSE)
		{
			if (current_depth < max_depth && cln->is_terminal() == IVP_FALSE)
			{
				sphere_against_ledgetree_node(cln->left_son(), ref query_pos, query_rad, current_depth + 1, max_depth);
				sphere_against_ledgetree_node(cln->right_son(), ref query_pos, query_rad, current_depth + 1, max_depth);
			}
			else
			{
				found_valid_sphere_node = IVP_TRUE;
			}
		}

		return;
	}

	internal static IVP_BOOL sphere_against_object(IVP_Real_Object obj, ref IVP_U_Point query_pos, IVP_DOUBLE query_rad, int max_depth)
	{
		found_valid_sphere_node = IVP_FALSE;

		if (obj.get_type() == IVP_POLYGON)
		{
			IVP_Compact_Surface* cs = ((IVP_SurfaceManager_Polygon)obj.get_surface_manager()).get_compact_surface();
			IVP_Compact_Ledgetree_Node* cln = cs->get_compact_ledge_tree_root();

			sphere_against_ledgetree_node(cln, ref query_pos, query_rad, 0, max_depth);

			return found_valid_sphere_node;
		}
		else if (obj.get_type() == IVP_BALL)
		{
			return sphere_overlaps_sphere_d(ref query_pos, query_rad, in obj.get_core().get_position_PSI(), obj.get_core().upper_limit_radius);
		}

		return IVP_FALSE;
	}
}

public partial class IVP_Sphere_Solver
{
	public void check_sphere_against_environment(in IVP_Sphere_Solver_Template tmpl, IVP_Environment env)
	{
		m_center.set(in tmpl.center);
		m_radius = tmpl.radius;
		m_max_traversal_depth = tmpl.max_traversal_depth;

		m_tree_manager = env.get_ov_tree_manager();
		IVP_OV_Node root = m_tree_manager.root;

		IVP_U_Float_Point sphere_bb_rlb = default, sphere_bb_pos = default;

		sphere_bb_rlb.set(m_radius, m_radius, m_radius);
		sphere_bb_pos.set(m_center.k[0], m_center.k[1], m_center.k[2]);

		recursively_collect_intruding_objects(root, ref sphere_bb_rlb, ref sphere_bb_pos);
		return;
	}

	private void recursively_collect_intruding_objects(IVP_OV_Node node, ref IVP_U_Float_Point query_rlb, ref IVP_U_Float_Point query_pos)
	{
		IVP_U_Float_Point node_luf = default, node_rlb = default, node_pos = default;
		IVP_FLOAT node_size = 0;

		m_tree_manager.get_luf_coordinates_ws(node, ref node_luf, ref node_size);
		node_rlb.set(node_size / 2.0f, node_size / 2.0f, node_size / 2.0f);
		node_pos.set(node_luf.k[0] + (node_size / 2.0f), node_luf.k[1] + (node_size / 2.0f), node_luf.k[2] + (node_size / 2.0f));

		{
			if (AABB_overlaps_AABB_d(ref node_rlb, ref node_pos, ref query_rlb, ref query_pos))
			{
				for (int i = 0; i < node.elements.len(); i++)
				{
					IVP_Real_Object query_object = node.elements.element_at(i).real_object;

					ref readonly IVP_U_Point pos = ref query_object.get_core().get_position_PSI();
					IVP_FLOAT rad = query_object.get_core().upper_limit_radius;

					if (sphere_overlaps_sphere_d(ref m_center, m_radius, in pos, rad) != IVP_FALSE)
					{
						IVP_U_Point query_center_object_space = default;

						IVP_Cache_Object co = query_object.get_cache_object();
						co.transform_position_to_object_coords(in m_center, ref query_center_object_space);

						if (sphere_against_object(query_object, ref query_center_object_space, m_radius, m_max_traversal_depth) != IVP_FALSE)
						{
							m_intruding_objects.add(query_object);
						}

						co.remove_reference();
					}
				}

				{
					for (int i = 0; i < node.children.len(); i++)
					{
						recursively_collect_intruding_objects(node.children.element_at(i), ref query_rlb, ref query_pos);
					}
				}
			}
		}

		return;
	}
}

