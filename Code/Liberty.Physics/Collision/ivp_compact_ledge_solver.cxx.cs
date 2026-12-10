using System;
using System.Runtime.CompilerServices;

using static Liberty.Physics.ivp_compact_ledge_solver_cxx;

namespace Liberty.Physics;

internal static class ivp_compact_ledge_solver_cxx
{
	internal static readonly sbyte[] ivp_uqr_mod_table = { 0, 2 * sizeof(IVP_FLOAT), 1 * sizeof(IVP_FLOAT), 0, 2 * sizeof(IVP_FLOAT) };

	internal const float IVP_KK_CHECK_0 = 0.001f;
	internal const float IVP_KK_CHECK_1 = 0.000001f;
}

public static unsafe partial class IVP_Compact_Ledge_Solver
{

	public static void calc_bounding_box(IVP_Compact_Ledge* c_ledge_in, ref IVP_U_Point min_extents_out, ref IVP_U_Point max_extents_out)
	{

		IVP_Compact_Triangle* tri = c_ledge_in->get_first_triangle();
		IVP_U_Float_Point min_extents = default, max_extents = default;

		{
			IVP_Compact_Edge* first_edge = tri->get_first_edge();
			IVP_U_Float_Point* any_ledge_point = give_object_coords(first_edge, c_ledge_in);
			min_extents.set(in *any_ledge_point);
			max_extents.set(in *any_ledge_point);
		}

		int tri_cnt = c_ledge_in->get_n_triangles() - 1;
		for (; tri_cnt >= 0; tri_cnt--, tri = tri->get_next_tri())
		{
			int edge_cnt;
			IVP_Compact_Edge* edge;
			for (edge_cnt = 2, edge = tri->get_first_edge();
				 edge_cnt >= 0;
				 edge_cnt--, edge = edge->get_next())
			{
				IVP_U_Float_Point* p = give_object_coords(edge, c_ledge_in);

				if (p->k[0] < min_extents.k[0])
				{
					min_extents.k[0] = p->k[0];
				}
				else if (p->k[0] > max_extents.k[0])
					max_extents.k[0] = p->k[0];

				if (p->k[1] < min_extents.k[1])
				{
					min_extents.k[1] = p->k[1];
				}
				else if (p->k[1] > max_extents.k[1])
					max_extents.k[1] = p->k[1];

				if (p->k[2] < min_extents.k[2])
				{
					min_extents.k[2] = p->k[2];
				}
				else if (p->k[2] > max_extents.k[2])
					max_extents.k[2] = p->k[2];
			}
		}
		min_extents_out.set(in min_extents);
		max_extents_out.set(in max_extents);
	}

	public static void get_all_ledges(IVP_Compact_Ledgetree_Node* node, IVP_U_BigVector_Ptr<IVP_Compact_Ledge> ledges_out)
	{
		if (node->is_terminal() != IVP_FALSE)
		{
			IVP_Compact_Ledge* ledge = node->get_compact_ledge();
			ledges_out.add(ledge);
		}
		else
		{
			IVP_Compact_Ledgetree_Node* ls = node->left_son();
			IVP_Compact_Ledgetree_Node* rs = node->right_son();
			get_all_ledges(ls, ledges_out);
			get_all_ledges(rs, ledges_out);
		}
	}

	public static void get_all_ledges(IVP_Compact_Surface* surface, IVP_U_BigVector_Ptr<IVP_Compact_Ledge> all_ledges_out)
	{
		get_all_ledges(surface->get_compact_ledge_tree_root(), all_ledges_out);
	}

	public static void calc_radius_to_given_center(IVP_Compact_Ledge* ledge, in IVP_U_Point center_in,
		ref IVP_DOUBLE radius_out, ref IVP_DOUBLE radius_dev_out)
	{
		IVP_DOUBLE q_max = 0.0f;
		IVP_DOUBLE dev_max = 0.0f;

		IVP_Compact_Triangle* tri;
		int t;
		for (t = ledge->get_n_triangles() - 1, tri = ledge->get_first_triangle();
			 t >= 0;
			 t--, tri = tri->get_next_tri())
		{
			IVP_Compact_Edge* e = tri->get_first_edge();
			IVP_U_Point hesse_vec = default;
			calc_hesse_vec_object_not_normized(e, ledge, ref hesse_vec);
			IVP_DOUBLE i_hv_len_squared = 1.0f / hesse_vec.quad_length();

			int j;
			for (j = 0; j < 3; j++, e++)
			{
				IVP_U_Point p = default;
				IVP_U_Float_Point* p_orig = give_object_coords(e, ledge);
				p.subtract(in *p_orig, in center_in);
				{
					IVP_DOUBLE q = p.quad_length();
					if (q > q_max) q_max = q;
				}
				{
					IVP_U_Point cp = default;
					cp.inline_calc_cross_product(in p, in hesse_vec);
					IVP_DOUBLE dev = cp.quad_length() * i_hv_len_squared;
					if (dev > dev_max)
					{
						dev_max = dev;
					}
				}
			}
		}
		q_max = IVP_Inline_Math.sqrtd(q_max);
		if (q_max > radius_out)
		{
			radius_out = q_max;
		}
		if (!Unsafe.IsNullRef(ref radius_dev_out))
		{
			dev_max = IVP_Inline_Math.sqrtd(dev_max);
			if (dev_max > radius_dev_out)
			{
				radius_dev_out = dev_max;
			}
		}
	}

	public static void calc_radius_to_given_center(IVP_Compact_Surface* c_surface_in, in IVP_U_Point center_in, ref IVP_DOUBLE radius_out, ref IVP_DOUBLE radius_dev_out)
	{
		radius_out = 0;
		radius_dev_out = 0;
		IVP_U_BigVector_Ptr<IVP_Compact_Ledge> all_ledges = new IVP_U_BigVector_Ptr<IVP_Compact_Ledge>(1024);
		get_all_ledges(c_surface_in, all_ledges);

		for (int l = all_ledges.len() - 1; l >= 0; l--)
		{
			IVP_Compact_Ledge* ledge = all_ledges.element_at(l);
			calc_radius_to_given_center(ledge, in center_in, ref radius_out, ref radius_dev_out);
		}
	}

	public static void calc_pos_other_space(IVP_Compact_Edge* P, IVP_Cache_Ledge_Point m_cache_P,
		IVP_Cache_Ledge_Point m_cache_other_space, ref IVP_U_Point res)
	{
		IVP_U_Float_Point* p_os = give_object_coords(P, m_cache_P);
		IVP_U_Point p_ws = default;
		m_cache_P.get_object_cache().m_world_f_object.inline_vmult4(in *p_os, ref p_ws);
		m_cache_other_space.clp_cache_object.m_world_f_object.inline_vimult4(in p_ws, ref res);
	}

	public static void transform_vec_other_space(in IVP_U_Point dir_os, IVP_Cache_Ledge_Point m_cache_dir,
		IVP_Cache_Ledge_Point m_cache_other_space, ref IVP_U_Point res)
	{
		IVP_U_Point dir_ws = default;
		m_cache_dir.clp_cache_object.m_world_f_object.inline_vmult3(in dir_os, ref dir_ws);
		m_cache_other_space.clp_cache_object.m_world_f_object.inline_vimult3(in dir_ws, ref res);
	}

	public static void transform_pos_other_space(in IVP_U_Float_Point pos_in_os, IVP_Cache_Ledge_Point m_cache_dir,
		IVP_Cache_Ledge_Point m_cache_other_space, ref IVP_U_Point res)
	{
		IVP_U_Point dir_ws = default;
		IVP_U_Point pos_os = default; pos_os.set(in pos_in_os);
		m_cache_dir.clp_cache_object.m_world_f_object.inline_vmult4(in pos_os, ref dir_ws);
		m_cache_other_space.clp_cache_object.m_world_f_object.inline_vimult4(in dir_ws, ref res);
	}

	public static void calc_unscaled_s_val_K_space(IVP_Compact_Ledge* c_ledge, IVP_Compact_Edge* edge, in IVP_U_Point p_object, ref IVP_Unscaled_S_Result result)
	{

		IVP_U_Float_Point* p0 = give_object_coords(edge, c_ledge);
		IVP_U_Float_Point* p1 = give_object_coords(edge->get_next(), c_ledge);
		IVP_U_Point d = default; d.subtract(in *p1, in *p0);
		IVP_U_Point d0 = default; d0.subtract(in *p0, in p_object);
		IVP_U_Point d1 = default; d1.subtract(in *p1, in p_object);
		IVP_DOUBLE a = -d.dot_product(in d0);
		IVP_DOUBLE b = d.dot_product(in d1);
		result.checks[0] = a;
		result.checks[1] = b;
	}

	public static void calc_unscaled_qr_vals_F_space(IVP_Compact_Ledge* c_ledge, IVP_Compact_Edge* tri, in IVP_U_Point p_object,
		ref IVP_Unscaled_QR_Result result)
	{
		int this_edge_index = tri->get_edge_index();

		IVP_Compact_Triangle* triangle = tri->get_triangle();

		IVP_U_Float_Point* tp = give_object_coords(triangle->get_edge(0), c_ledge);
		IVP_U_Float_Point* tp_next = give_object_coords(triangle->get_edge(1), c_ledge);
		IVP_U_Float_Point* tp_prev = give_object_coords(triangle->get_edge(2), c_ledge);

		IVP_U_Point R = default, Q = default, Pvec = default;
		Q.subtract(in *tp, in *tp_next);
		R.subtract(in *tp_prev, in *tp_next);

		IVP_DOUBLE QQ = Q.quad_length();
		IVP_DOUBLE RR = R.quad_length();

		Pvec.subtract(in p_object, in *tp_next);

		IVP_DOUBLE QR = R.dot_product(in Q);

		IVP_DOUBLE QQRR = QQ * RR;
		IVP_DOUBLE QRQR = QR * QR;
		IVP_DOUBLE Det = (QQRR - QRQR);

		IVP_DOUBLE sq = Pvec.dot_product(in Q);
		IVP_DOUBLE sr = Pvec.dot_product(in R);

		IVP_DOUBLE q = (RR * sq - sr * QR);
		IVP_DOUBLE r = (QQ * sr - sq * QR);

		result.scale = Det;

		ref byte res = ref Unsafe.As<IVP_FLOAT, byte>(ref result.checks[0]);
		Unsafe.As<byte, IVP_FLOAT>(ref Unsafe.Add(ref res, ivp_uqr_mod_table[this_edge_index])) = r;
		Unsafe.As<byte, IVP_FLOAT>(ref Unsafe.Add(ref res, ivp_uqr_mod_table[this_edge_index + 1])) = Det - q - r;
		Unsafe.As<byte, IVP_FLOAT>(ref Unsafe.Add(ref res, ivp_uqr_mod_table[this_edge_index + 2])) = q;
	}

	public static IVP_RETURN_TYPE calc_unscaled_KK_vals(IVP_KK_Input @in, ref IVP_Unscaled_KK_Result result)
	{
		ref readonly IVP_U_Point norm = ref @in.cross_KL_Los;
		IVP_DOUBLE quad_dist = norm.quad_length();

		if (quad_dist > (P_DOUBLE_RES * P_DOUBLE_RES * P_MAX_OBJECT_SIZE * P_MAX_OBJECT_SIZE))
		{
			IVP_U_Point K_area = default;
			IVP_U_Point L_area = default;
			K_area.calc_cross_product(in @in.Kvec_Los, in norm);
			L_area.calc_cross_product(in @in.Lvec_Los, in norm);

			IVP_DOUBLE a, b, x, ab;
			a = K_area.dot_product(in *@in.L_Los[0]);
			b = K_area.dot_product(in *@in.L_Los[1]);
			x = K_area.dot_product(in @in.K_Los[0]);
			ab = a - b;
			result.checks_L[0] = (a - x) * ab;
			result.checks_L[1] = (x - b) * ab;

			a = L_area.dot_product(in @in.K_Los[0]);
			b = L_area.dot_product(in @in.K_Los[1]);
			x = L_area.dot_product(in *@in.L_Los[0]);
			ab = a - b;
			result.checks_K[0] = (a - x) * ab;
			result.checks_K[1] = (x - b) * ab;

			return IVP_OK;
		}

		IVP_DOUBLE min_qdist = P_DOUBLE_MAX;
		Span<IVP_FLOAT> check_pos = stackalloc IVP_FLOAT[] { -1.0f, 0.5f, 2.0f, 0.0f, 1.0f,
			0 - IVP_KK_CHECK_0, 0 + IVP_KK_CHECK_0, 1 - IVP_KK_CHECK_0, 1 + IVP_KK_CHECK_0,
			0 - IVP_KK_CHECK_1, 0 + IVP_KK_CHECK_1, 1 - IVP_KK_CHECK_1, 1 + IVP_KK_CHECK_1
		};

		{
			IVP_Compact_Ledge* ledge_L = @in.cache_L.get_compact_ledge();
			for (int i = 0; i < 11; i++)
			{
				IVP_FLOAT pos = check_pos[i];
				IVP_U_Point pK_Los = default; pK_Los.set_interpolate(in @in.K_Los[0], in @in.K_Los[1], pos);
				IVP_DOUBLE qdist = quad_dist_edge_to_point_K_space(ledge_L, @in.L, in pK_Los);
				if (qdist < min_qdist)
				{
					min_qdist = qdist;
					result.checks_K[0] = pos;
					result.checks_K[1] = 1.0f - pos;
					IVP_Unscaled_S_Result sr = default;
					calc_unscaled_s_val_K_space(ledge_L, @in.L, in pK_Los, ref sr);
					result.checks_L[0] = sr.checks[0];
					result.checks_L[1] = sr.checks[1];
				}
			}
		}
		{
			IVP_Array2<IVP_U_Point> L_Kos = default;
			transform_pos_other_space(in *@in.L_Los[0], @in.cache_L, @in.cache_K, ref L_Kos[0]);
			transform_pos_other_space(in *@in.L_Los[1], @in.cache_L, @in.cache_K, ref L_Kos[1]);

			IVP_Compact_Ledge* ledge_K = @in.cache_K.get_compact_ledge();
			for (int i = 0; i < 9; i++)
			{
				IVP_FLOAT pos = check_pos[i];
				IVP_U_Point pL_Kos = default; pL_Kos.set_interpolate(in L_Kos[0], in L_Kos[1], pos);
				IVP_DOUBLE qdist = quad_dist_edge_to_point_K_space(ledge_K, @in.K, in pL_Kos);
				if (qdist < min_qdist)
				{
					min_qdist = qdist;
					result.checks_L[0] = pos;
					result.checks_L[1] = 1.0f - pos;
					IVP_Unscaled_S_Result sr = default;
					calc_unscaled_s_val_K_space(ledge_K, @in.K, in pL_Kos, ref sr);
					result.checks_K[0] = sr.checks[0];
					result.checks_K[1] = sr.checks[1];
				}
			}
		}
		return IVP_FAULT;
	}

	public static void calc_hesse_object(IVP_Compact_Edge* edge, IVP_Compact_Ledge* ledge, ref IVP_U_Hesse hesse_out_os)
	{
		IVP_U_Float_Point* p0 = give_object_coords(edge, ledge);
		IVP_U_Float_Point* p1 = give_object_coords(edge->get_next(), ledge);
		IVP_U_Float_Point* p2 = give_object_coords(edge->get_prev(), ledge);
		hesse_out_os.calc_hesse(in *p0, in *p2, in *p1);
		hesse_out_os.normize_hesse();
	}

	public static void calc_hesse_vec_object_not_normized(IVP_Compact_Edge* edge, IVP_Compact_Ledge* ledge, ref IVP_U_Point out_vec)
	{
		IVP_U_Float_Point* p0 = give_object_coords(edge, ledge);
		IVP_U_Float_Point* p1 = give_object_coords(edge->get_next(), ledge);
		IVP_U_Float_Point* p2 = give_object_coords(edge->get_prev(), ledge);
		out_vec.inline_set_vert_to_area_defined_by_three_points(in *p0, in *p2, in *p1);
	}

	public static IVP_DOUBLE quad_dist_edge_to_point_K_space(IVP_Compact_Ledge* ledge_K, IVP_Compact_Edge* K, in IVP_U_Point object_pos)
	{
		IVP_U_Float_Point* p0 = give_object_coords(K, ledge_K);
		IVP_U_Float_Point* p1 = give_object_coords(K->get_next(), ledge_K);
		IVP_U_Point vec_world = default;
		vec_world.inline_set_vert_to_area_defined_by_three_points(in *p0, in *p1, in object_pos);

		IVP_DOUBLE iqlen = 1.0f / p0->quad_distance_to(in *p1);
		return vec_world.quad_length() * iqlen;
	}

	public static IVP_DOUBLE calc_qlen_PF_F_space(IVP_Compact_Ledge* ledge, IVP_Compact_Triangle* tri, in IVP_U_Point object_pos)
	{

		IVP_Compact_Edge* e = tri->get_first_edge();
		IVP_Unscaled_QR_Result qr = default;
		calc_unscaled_qr_vals_F_space(ledge, e, in object_pos, ref qr);

		if (qr.is_outside() == IVP_FALSE)
		{
			IVP_U_Point normal = default;
			IVP_U_Float_Point* start_point = give_object_coords(e, ledge);
			calc_hesse_vec_object_not_normized(e, ledge, ref normal);
			IVP_DOUBLE inv_qlen = 1.0f / normal.quad_length();
			IVP_DOUBLE res = normal.dot_product(in object_pos) - normal.dot_product(in *start_point);
			return res * res * inv_qlen;
		}
		IVP_DOUBLE qres = P_DOUBLE_MAX;
		for (int i = 2; i >= 0; i--)
		{
			e = tri->get_edge(i);
			IVP_Unscaled_S_Result sr = default;
			calc_unscaled_s_val_K_space(ledge, e, in object_pos, ref sr);
			if (sr.checks[0] < 0)
			{
				IVP_U_Float_Point* e_object = give_object_coords(e, ledge);
				IVP_DOUBLE qdist1 = object_pos.quad_distance_to(in *e_object);
				if (qdist1 < qres) qres = qdist1;
				continue;
			}
			if (sr.checks[1] < 0) continue;
			IVP_DOUBLE qdist = quad_dist_edge_to_point_K_space(ledge, e, in object_pos);
			if (qdist < qres) qres = qdist;
		}
		return qres;
	}

	public static IVP_DOUBLE calc_qlen_PP_P_space(IVP_Compact_Ledge* P_ledge, IVP_Compact_Edge* P, in IVP_U_Point P_Pos)
	{
		IVP_U_Float_Point* P_os = give_object_coords(P, P_ledge);
		return P_Pos.quad_distance_to(in *P_os);
	}

	public static IVP_DOUBLE calc_qlen_PK_K_space(in IVP_U_Point P_in_K_space, IVP_Compact_Ledge* K_ledge, IVP_Compact_Edge* K)
	{
		IVP_Unscaled_S_Result sr = default;
		calc_unscaled_s_val_K_space(K_ledge, K, in P_in_K_space, ref sr);

		if (sr.is_outside() == IVP_FALSE)
		{
			return quad_dist_edge_to_point_K_space(K_ledge, K, in P_in_K_space);
		}

		if (sr.checks[0] < 0.0f)
		{
			return calc_qlen_PP_P_space(K_ledge, K, in P_in_K_space);
		}
		return calc_qlen_PP_P_space(K_ledge, K->get_next(), in P_in_K_space);
	}

	public static void give_world_coords_AT(IVP_Compact_Edge* edge, IVP_Cache_Ledge_Point clp, ref IVP_U_Point p_ws_out)
	{
		IVP_U_Float_Point* p_os = give_object_coords(edge, clp);
		clp.get_object_cache().transform_position_to_world_coords(in *p_os, ref p_ws_out);
	}

	public static IVP_DOUBLE calc_qlen_KK(IVP_Compact_Edge* K, IVP_Compact_Edge* L, IVP_Cache_Ledge_Point m_cache_K, IVP_Cache_Ledge_Point m_cache_L)
	{
		IVP_KK_Input kkin = new IVP_KK_Input(K, L, m_cache_K, m_cache_L);
		IVP_Unscaled_KK_Result kkr = default;
		calc_unscaled_KK_vals(kkin, ref kkr);

		if (kkr.is_outside_L() == IVP_FALSE)
		{
			if (kkr.checks_K[0] <= 0.0f)
			{
				return calc_qlen_PK_K_space(in kkin.K_Los[0], m_cache_L.get_compact_ledge(), L);
			}
			if (kkr.checks_K[1] <= 0.0f)
			{
				return calc_qlen_PK_K_space(in kkin.K_Los[1], m_cache_L.get_compact_ledge(), L);
			}
			return kkin.calc_quad_distance_edge_edge();
		}
		if (kkr.is_outside_K() == IVP_FALSE)
		{
			if (kkr.checks_L[0] <= 0.0f)
			{
				IVP_U_Point L_Kos = default;
				calc_pos_other_space(L, m_cache_L, m_cache_K, ref L_Kos);
				return calc_qlen_PK_K_space(in L_Kos, m_cache_K.get_compact_ledge(), K);
			}
			if (kkr.checks_L[1] <= 0.0f)
			{
				IVP_U_Point L_Kos = default;
				calc_pos_other_space(L->get_next(), m_cache_L, m_cache_K, ref L_Kos);
				return calc_qlen_PK_K_space(in L_Kos, m_cache_K.get_compact_ledge(), K);
			}
			throw ivp_fatal_error();
		}

		IVP_Compact_Edge** pK = stackalloc IVP_Compact_Edge*[2];
		IVP_Compact_Edge** pL = stackalloc IVP_Compact_Edge*[2];
		pK[0] = K;
		pK[1] = K->get_next();
		pL[0] = L;
		pL[1] = L->get_next();

		IVP_DOUBLE min_len = P_DOUBLE_MAX;
		IVP_Compact_Edge* min_Kp = null;
		int i;
		for (i = 0; i <= 1; i++)
		{
			IVP_U_Point L_Kos = default;
			calc_pos_other_space(pL[i], m_cache_L, m_cache_K, ref L_Kos);
			IVP_DOUBLE h_len = calc_qlen_PK_K_space(in L_Kos, m_cache_K.get_compact_ledge(), K);
			if (h_len < min_len)
			{
				min_len = h_len;
				min_Kp = pL[i];
			}
			IVP_DOUBLE h_len_2 = calc_qlen_PK_K_space(in kkin.K_Los[i], m_cache_L.get_compact_ledge(), L);
			if (h_len_2 < min_len)
			{
				min_len = h_len_2;
				min_Kp = pK[i];
			}
		}
		return min_len;
	}
}

public unsafe partial class IVP_KK_Input
{
	public IVP_KK_Input(IVP_Compact_Edge* K_in, IVP_Compact_Edge* L_in, IVP_Cache_Ledge_Point m_cache_K, IVP_Cache_Ledge_Point m_cache_L)
	{
		K = K_in;
		L = L_in;
		IVP_U_Float_Point* K_os = IVP_Compact_Ledge_Solver.give_object_coords(K, m_cache_K);
		IVP_U_Float_Point* K_next_os = IVP_Compact_Ledge_Solver.give_object_coords(K->get_next(), m_cache_K);
		IVP_U_Point Kvec_Kos = default;
		Kvec_Kos.subtract(in *K_next_os, in *K_os);
		IVP_Compact_Ledge_Solver.transform_vec_other_space(in Kvec_Kos, m_cache_K, m_cache_L, ref Kvec_Los);
		cache_K = m_cache_K;
		cache_L = m_cache_L;

		IVP_Compact_Ledge_Solver.calc_pos_other_space(K, m_cache_K, m_cache_L, ref K_Los[0]);
		IVP_Compact_Ledge_Solver.calc_pos_other_space(K->get_next(), m_cache_K, m_cache_L, ref K_Los[1]);

		IVP_U_Float_Point* L_os = IVP_Compact_Ledge_Solver.give_object_coords(L, m_cache_L);
		IVP_U_Float_Point* L_next_os = IVP_Compact_Ledge_Solver.give_object_coords(L->get_next(), m_cache_L);
		L_Los[0] = L_os;
		L_Los[1] = L_next_os;
		Lvec_Los.subtract(in *L_next_os, in *L_os);

		cross_KL_Los.calc_cross_product(in Kvec_Los, in Lvec_Los);
	}

	public IVP_DOUBLE calc_quad_distance_edge_edge()
	{
		IVP_DOUBLE quad_dist = cross_KL_Los.quad_length();
		if (quad_dist > (P_DOUBLE_RES * P_DOUBLE_RES))
		{
			IVP_DOUBLE a = cross_KL_Los.dot_product(in K_Los[0]);
			IVP_DOUBLE b = cross_KL_Los.dot_product(in *L_Los[0]);
			return (a - b) * (a - b) / quad_dist;
		}
		return IVP_Compact_Ledge_Solver.calc_qlen_PK_K_space(in K_Los[0], L->get_compact_ledge(), L);
	}
}
