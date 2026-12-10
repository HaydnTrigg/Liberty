
using System;

namespace Liberty.Physics;

public unsafe partial class IVP_Mindist_Minimize_Solver
{
	static IVP_Mindist_Minimize_Solver()
	{
		init_mms_function_table();
	}

	protected IVP_BOOL check_loop_hash(IVP_SYNAPSE_POLYGON_STATUS i_s0, IVP_Compact_Edge* i_e0,
		IVP_SYNAPSE_POLYGON_STATUS i_s1, IVP_Compact_Edge* i_e1)
	{
		int x0 = (int)(nint)i_e0 | (int)i_s0;
		int x1 = (int)(nint)i_e1 | (int)i_s1;

		if (x0 < x1)
		{
			int h = x0; x0 = x1; x1 = h;
		}

		for (int i = loop_hash_size - 1; i >= 0; i--)
		{
			ref IVP_MM_Loop_Hash_Struct s = ref loop_hash[i];
			if (s.a == x0 && s.b == x1)
			{
				return IVP_TRUE;
			}
		}
		if (loop_hash_size >= IVP_LOOP_LIST_SIZE)
		{
			return IVP_TRUE;
		}
		loop_hash[loop_hash_size].a = x0;
		loop_hash[loop_hash_size].b = x1;
		loop_hash_size++;
		return IVP_FALSE;
	}

	public void pierce_mindist()
	{

		IVP_Synapse_Real syn_pierce;
		IVP_Synapse_Real syn_other = mindist.get_sorted_synapse(0);
		if (syn_other.get_status() != IVP_ST_BACKSIDE)
		{
			syn_pierce = mindist.get_sorted_synapse(1);
		}
		else
		{
			syn_pierce = syn_other;
			syn_other = mindist.get_sorted_synapse(1);
		}

		ref IVP_U_Point syn_other_Fos = ref pos_opposite_BacksideOs;

		IVP_Compact_Edge* F = syn_pierce.edge;
		IVP_Compact_Edge* pierced_tri;

		pierced_tri = IVP_Compact_Ledge_Solver.minimize_on_other_side(F, in syn_other_Fos);

		syn_pierce.update_synapse(pierced_tri, IVP_ST_TRIANGLE);
	}

	protected IVP_MRC_TYPE p_minimize_FF(IVP_Compact_Edge* A, IVP_Compact_Edge* B, IVP_Cache_Ledge_Point m_cache_A, IVP_Cache_Ledge_Point m_cache_B)
	{

		IVP_DOUBLE min_qdist = P_DOUBLE_MAX;

		{
			IVP_Compact_Edge* pA, pB;
			int a, b;
			for (pA = A, a = 0; a < 3; pA = pA->get_next(), a++)
			{
				for (pB = B, b = 0; b < 3; pB = pB->get_next(), b++)
				{
					IVP_U_Point pos_B_ws = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(pB, m_cache_B, ref pos_B_ws);
					IVP_U_Point pos_A_ws = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(pA, m_cache_A, ref pos_A_ws);
					IVP_DOUBLE qdist = pos_A_ws.quad_distance_to(in pos_B_ws);
					;
					if (qdist < min_qdist)
					{
						m_cache_A.tmp.synapse.update_synapse(pA, IVP_ST_POINT);
						m_cache_B.tmp.synapse.update_synapse(pB, IVP_ST_POINT);
						min_qdist = qdist;
					}
				}
			}
		}
		IVP_Array2<IVP_Cache_Ledge_Point> cc_A = default; cc_A[0] = m_cache_A; cc_A[1] = m_cache_B;
		IVP_Array2<IVP_Cache_Ledge_Point> cc_B = default; cc_B[0] = m_cache_B; cc_B[1] = m_cache_A;
		IVP_Compact_Edge** tabA = stackalloc IVP_Compact_Edge*[2]; tabA[0] = A; tabA[1] = B;
		IVP_Compact_Edge** tabB = stackalloc IVP_Compact_Edge*[2]; tabB[0] = B; tabB[1] = A;
		{
			for (int i = 0; i < 2; i++)
			{
				IVP_Compact_Edge* pA;
				IVP_Compact_Edge* pB = tabB[i];
				int a;
				IVP_U_Hesse hesse_B = default;
				IVP_Compact_Ledge_Solver.calc_hesse_object(pB, cc_B[i].get_compact_ledge(), ref hesse_B);

				for (pA = tabA[i], a = 0; a < 3; pA = pA->get_next(), a++)
				{
					IVP_U_Point pA_Bos = default;
					IVP_Compact_Ledge_Solver.calc_pos_other_space(pA, cc_A[i], cc_B[i], ref pA_Bos);
					IVP_Unscaled_QR_Result qr = default;
					IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(cc_B[i].get_compact_ledge(), pB, in pA_Bos, ref qr);
					if (qr.is_outside() == IVP_FALSE)
					{
						IVP_DOUBLE qdist = hesse_B.get_dist(in pA_Bos);
						qdist *= qdist;
						if (qdist * (1 + P_DOUBLE_RES) < min_qdist)
						{
							cc_A[i].tmp.synapse.update_synapse(pA, IVP_ST_POINT);
							cc_B[i].tmp.synapse.update_synapse(pB, IVP_ST_TRIANGLE);
							min_qdist = qdist;
						}
					}
				}
			}
		}

		{
			int i;
			for (i = 0; i < 2; i++)
			{
				IVP_Compact_Edge* pA, pB;
				int a, b;
				for (pB = tabB[i], b = 0; b < 3; pB = pB->get_next(), b++)
				{
					IVP_U_Point pB_Aos = default;
					IVP_Compact_Ledge_Solver.calc_pos_other_space(pB, cc_B[i], cc_A[i], ref pB_Aos);

					for (pA = tabA[i], a = 0; a < 3; pA = pA->get_next(), a++)
					{
						IVP_Unscaled_S_Result sr = default;
						IVP_Compact_Ledge_Solver.calc_unscaled_s_val_K_space(cc_A[i].get_compact_ledge(), pA, in pB_Aos, ref sr);
						if (sr.is_outside() != IVP_FALSE) continue;
						IVP_DOUBLE qdist = IVP_Compact_Ledge_Solver.quad_dist_edge_to_point_K_space(cc_A[i].get_compact_ledge(), pA, in pB_Aos);
						if (qdist * (1 + P_DOUBLE_RES) < min_qdist)
						{
							cc_A[i].tmp.synapse.update_synapse(pA, IVP_ST_EDGE);
							cc_B[i].tmp.synapse.update_synapse(pB, IVP_ST_POINT);
							min_qdist = qdist;
						}
					}
				}
			}
		}
		{
			IVP_Compact_Edge* pA, pB;
			int a, b;
			for (pA = A, a = 0; a < 3; pA = pA->get_next(), a++)
			{
				for (pB = B, b = 0; b < 3; pB = pB->get_next(), b++)
				{
					IVP_KK_Input kkin = new IVP_KK_Input(pA, pB, m_cache_A, m_cache_B);
					IVP_Unscaled_KK_Result kkr = default;
					IVP_Compact_Ledge_Solver.calc_unscaled_KK_vals(kkin, ref kkr);
					if (kkr.is_outside_K() != IVP_FALSE) continue;
					if (kkr.is_outside_L() != IVP_FALSE) continue;

					IVP_DOUBLE qdist = kkin.calc_quad_distance_edge_edge();
					if (qdist * (1 + P_DOUBLE_RES) < min_qdist)
					{
						m_cache_A.tmp.synapse.update_synapse(pA, IVP_ST_EDGE);
						m_cache_B.tmp.synapse.update_synapse(pB, IVP_ST_EDGE);
						min_qdist = qdist;
					}
				}
			}
		}

		IVP_Synapse_Real syn0, syn1, syn_h;
		syn0 = m_cache_A.tmp.synapse;
		syn1 = m_cache_B.tmp.synapse;
		IVP_Cache_Ledge_Point m_cache_0, m_cache_1;

		m_cache_0 = m_cache_A;
		m_cache_1 = m_cache_B;

		if ((syn1.get_status() == IVP_ST_POINT) && (syn0.get_status() != IVP_ST_POINT))
		{
			syn_h = syn0; syn0 = syn1; syn1 = syn_h;
			m_cache_0 = m_cache_B;
			m_cache_1 = m_cache_A;
		}

		sort_synapses(m_cache_0.tmp.synapse, m_cache_1.tmp.synapse);

		IVP_Compact_Edge* e0 = syn0.edge;
		IVP_Compact_Edge* e1 = syn1.edge;

		IVP_MRC_TYPE ret_val = IVP_MRC_UNINITIALIZED;

		switch (syn0.get_status())
		{
			case IVP_ST_POINT:
				{
					switch (syn1.get_status())
					{
						case IVP_ST_POINT:
							{
								ret_val = p_minimize_PP(e0, e1, m_cache_0, m_cache_1);
								break;
							}
						case IVP_ST_EDGE:
							{
								ret_val = p_minimize_PK(e0, e1, m_cache_0, m_cache_1);
								break;
							}
						case IVP_ST_TRIANGLE:
							{
								ret_val = p_minimize_PF(e0, e1, m_cache_0, m_cache_1);
								break;
							}
						default:
							throw ivp_fatal_error();
					}
					break;
				}
			case IVP_ST_EDGE:
				{
					switch (syn1.get_status())
					{
						case IVP_ST_EDGE:
							{
								ret_val = p_minimize_KK(e0, e1, m_cache_0, m_cache_1);
								break;
							}
						default:
							throw ivp_fatal_error();
					}
					break;
				}
			default:
				throw ivp_fatal_error();
		}

		return ret_val;
	}

	protected static IVP_MRC_TYPE minimize_default_poly_poly(IVP_Mindist_Minimize_Solver mms)
	{
		IVP_Synapse_Real syn0, syn1;

		syn0 = mms.mindist.get_sorted_synapse(0);
		syn1 = mms.mindist.get_sorted_synapse(1);

		IVP_Polygon poly_0 = syn0.get_object().to_poly();
		IVP_Polygon poly_1 = syn1.get_object().to_poly();

		IVP_Compact_Edge* e0 = syn0.edge;
		IVP_Compact_Edge* e1 = syn1.edge;

		IVP_Cache_Ledge_Point m_cache_0 = new IVP_Cache_Ledge_Point(poly_0, e0->get_compact_ledge());
		IVP_Cache_Ledge_Point m_cache_1 = new IVP_Cache_Ledge_Point(poly_1, e1->get_compact_ledge());

		m_cache_0.tmp.synapse = syn0;
		m_cache_1.tmp.synapse = syn1;

		IVP_MRC_TYPE ret_val = IVP_MRC_UNINITIALIZED;

		switch ((int)syn0.get_status() * (int)IVP_ST_MAX_LEGAL + (int)syn1.get_status())
		{
			case (int)IVP_ST_POINT * (int)IVP_ST_MAX_LEGAL + (int)IVP_ST_POINT:
				{
					ret_val = mms.p_minimize_PP(e0, e1, m_cache_0, m_cache_1);
					break;
				}
			case (int)IVP_ST_POINT * (int)IVP_ST_MAX_LEGAL + (int)IVP_ST_EDGE:
				{
					ret_val = mms.p_minimize_PK(e0, e1, m_cache_0, m_cache_1);
					break;
				}
			case (int)IVP_ST_POINT * (int)IVP_ST_MAX_LEGAL + (int)IVP_ST_TRIANGLE:
				{
					ret_val = mms.p_minimize_PF(e0, e1, m_cache_0, m_cache_1);
					break;
				}
			case (int)IVP_ST_EDGE * (int)IVP_ST_MAX_LEGAL + (int)IVP_ST_EDGE:
				{
					ret_val = mms.p_minimize_KK(e0, e1, m_cache_0, m_cache_1);
					break;
				}
			default:
				{
					ret_val = mms.p_minimize_FF(e0, e1, m_cache_0, m_cache_1);
					break;
				}
		}

		m_cache_0.remove_reference();
		m_cache_1.remove_reference();

		return ret_val;
	}

	protected static IVP_MRC_TYPE minimize_PB(IVP_Mindist_Minimize_Solver mms)
	{
		throw ivp_fatal_error();
	}

	protected static IVP_MRC_TYPE minimize_B_POLY(IVP_Mindist_Minimize_Solver mms)
	{
		IVP_Synapse_Real syn_B = mms.mindist.get_synapse(0);
		IVP_Ball ball = syn_B.get_object().to_ball();
		IVP_Cache_Ball m_cache_B = new IVP_Cache_Ball();
		m_cache_B.@object = ball;
		m_cache_B.cache_object = ball.get_cache_object();
		m_cache_B.tmp.synapse = syn_B;

		IVP_Synapse_Real syn_P = mms.mindist.get_synapse(1);
		IVP_Polygon poly_P = syn_P.get_object().to_poly();
		IVP_Compact_Edge* P = syn_P.edge;

		IVP_Cache_Ledge_Point m_cache_P = new IVP_Cache_Ledge_Point(poly_P, P->get_compact_ledge());
		m_cache_P.tmp.synapse = syn_P;

		IVP_MRC_TYPE ret_val;
		switch (syn_P.get_status())
		{
			case IVP_ST_POINT:
				ret_val = mms.p_minimize_BP(m_cache_B, P, m_cache_P);
				break;

			case IVP_ST_EDGE:
				ret_val = mms.p_minimize_BK(m_cache_B, P, m_cache_P);
				break;
			case IVP_ST_TRIANGLE:
				ret_val = mms.p_minimize_BF(m_cache_B, P, m_cache_P);
				break;
			default:
				ret_val = IVP_MRC_UNINITIALIZED;
				throw ivp_fatal_error();
		}
		m_cache_P.remove_reference();
		m_cache_B.cache_object.remove_reference();
		return ret_val;
	}

	protected static IVP_MRC_TYPE minimize_KB(IVP_Mindist_Minimize_Solver mms)
	{
		throw ivp_fatal_error();
	}

	protected static IVP_MRC_TYPE minimize_FB(IVP_Mindist_Minimize_Solver mms)
	{
		throw ivp_fatal_error();
	}

	protected static IVP_MRC_TYPE minimize_swapped_poly_poly(IVP_Mindist_Minimize_Solver mms)
	{
		mms.swap_synapses();
		return minimize_default_poly_poly(mms);
	}

	protected static IVP_MRC_TYPE minimize_BB(IVP_Mindist_Minimize_Solver mms)
	{
		IVP_Synapse_Real syn_A = mms.mindist.get_synapse(0);
		IVP_Ball ball_A = syn_A.get_object().to_ball();
		IVP_Cache_Object m_cache_A;
		m_cache_A = ball_A.get_cache_object();

		IVP_Synapse_Real syn_B = mms.mindist.get_synapse(1);
		IVP_Ball ball_B = syn_B.get_object().to_ball();
		IVP_Cache_Object m_cache_B;
		m_cache_B = ball_B.get_cache_object();

		ref readonly IVP_U_Point A = ref m_cache_A.m_world_f_object.get_position();
		ref readonly IVP_U_Point B = ref m_cache_B.m_world_f_object.get_position();

		mms.mindist.contact_plane.subtract(in A, in B);
		IVP_DOUBLE qlen = mms.mindist.contact_plane.quad_length();
		IVP_DOUBLE inv_len;
		if (IVP_Inline_Math.fabsd(qlen) > P_DOUBLE_EPS)
		{
			inv_len = IVP_Fast_Math.isqrt(qlen, 3);
		}
		else
		{
			inv_len = 1.0f;
		}
		mms.mindist.len_numerator = qlen * inv_len - mms.mindist.sum_extra_radius;
		mms.mindist.contact_plane.mult(inv_len);

		IVP_U_Float_Point diff_center = default;
		diff_center.subtract(in m_cache_A.core_pos, in m_cache_B.core_pos);
		mms.mindist.contact_dot_diff_center = diff_center.dot_product(in mms.mindist.contact_plane);

		m_cache_A.remove_reference();
		m_cache_B.remove_reference();
		return IVP_MRC_OK;
	}

	protected static IVP_MRC_TYPE minimize_illegal(IVP_Mindist_Minimize_Solver mms)
	{
		throw ivp_fatal_error();
	}

	public static void init_mms_function_table()
	{
		for (int i = 0; i < (int)IVP_ST_MAX_LEGAL; i++)
		{
			for (int j = 0; j < (int)IVP_ST_MAX_LEGAL; j++)
			{
				mms_function_table[i, j] = minimize_illegal;
			}
		}
		mms_function_table[(int)IVP_ST_POINT, (int)IVP_ST_POINT] = minimize_default_poly_poly;
		mms_function_table[(int)IVP_ST_POINT, (int)IVP_ST_EDGE] = minimize_default_poly_poly;
		mms_function_table[(int)IVP_ST_POINT, (int)IVP_ST_TRIANGLE] = minimize_default_poly_poly;
		mms_function_table[(int)IVP_ST_POINT, (int)IVP_ST_BALL] = minimize_PB;

		mms_function_table[(int)IVP_ST_EDGE, (int)IVP_ST_POINT] = minimize_swapped_poly_poly;
		mms_function_table[(int)IVP_ST_EDGE, (int)IVP_ST_EDGE] = minimize_default_poly_poly;
		mms_function_table[(int)IVP_ST_EDGE, (int)IVP_ST_TRIANGLE] = minimize_illegal;
		mms_function_table[(int)IVP_ST_EDGE, (int)IVP_ST_BALL] = minimize_KB;

		mms_function_table[(int)IVP_ST_TRIANGLE, (int)IVP_ST_POINT] = minimize_swapped_poly_poly;
		mms_function_table[(int)IVP_ST_TRIANGLE, (int)IVP_ST_EDGE] = minimize_illegal;
		mms_function_table[(int)IVP_ST_TRIANGLE, (int)IVP_ST_TRIANGLE] = minimize_default_poly_poly;
		mms_function_table[(int)IVP_ST_TRIANGLE, (int)IVP_ST_BALL] = minimize_FB;

		mms_function_table[(int)IVP_ST_BALL, (int)IVP_ST_POINT] = minimize_B_POLY;
		mms_function_table[(int)IVP_ST_BALL, (int)IVP_ST_EDGE] = minimize_B_POLY;
		mms_function_table[(int)IVP_ST_BALL, (int)IVP_ST_TRIANGLE] = minimize_B_POLY;
		mms_function_table[(int)IVP_ST_BALL, (int)IVP_ST_BALL] = minimize_BB;
	}
}

public unsafe partial class IVP_Mindist
{
	protected internal virtual void mindist_rescue_push()
	{

		IVP_Real_Object obj0 = get_synapse(0).get_object();
		IVP_Real_Object obj1 = get_synapse(1).get_object();

		obj0.get_environment().get_anomaly_manager().inter_penetration(this, obj0, obj1);
	}

	public IVP_MRC_TYPE recalc_invalid_mindist()
	{
		IVP_Time_CODE tc = this.get_environment().get_current_time_code();
		if (recalc_time_stamp == tc)
		{
			return IVP_MRC_ALREADY_CALCULATED;
		}
		recalc_time_stamp = tc;

		IVP_Mindist_Minimize_Solver mms = new IVP_Mindist_Minimize_Solver(this);
		mms.P_Finish_Counter = 0;

		while (true)
		{
			IVP_MRC_TYPE res = mms.recalc_mindist_sub();
			if (res == IVP_MRC_OK)
			{
				recalc_result = IVP_MDRR_OK;
				return res;
			}
			recalc_result = IVP_MDRR_INTRUSION;

			switch (res)
			{
				case IVP_MRC_BACKSIDE:
					{
						mms.pierce_mindist();
						goto case IVP_MRC_ENDLESS_LOOP;
					}
				case IVP_MRC_ENDLESS_LOOP:
					{
						if (this.mindist_function == IVP_MF_PHANTOM ||
							this.mindist_status == IVP_MD_HULL_RECURSIVE)
						{
							return res;
						}
						mindist_rescue_push();
						return res;
					}
				default:
					throw ivp_fatal_error();
			}
		}
	}

	public IVP_MRC_TYPE recalc_mindist()
	{
		IVP_Time_CODE tc = this.get_environment().get_current_time_code();
		if (recalc_time_stamp == tc)
		{
			return IVP_MRC_ALREADY_CALCULATED;
		}

		recalc_time_stamp = tc;

		IVP_Mindist_Minimize_Solver mms = new IVP_Mindist_Minimize_Solver(this);
		int pierce_counter = 0;
		while (true)
		{
			IVP_MRC_TYPE res = mms.recalc_mindist_sub();
			if (res == IVP_MRC_OK)
			{
				recalc_result = IVP_MDRR_OK;
				return res;
			}
			recalc_result = IVP_MDRR_INTRUSION;

			switch (res)
			{
				case IVP_MRC_BACKSIDE:
					{
						mms.pierce_mindist();
						if (++pierce_counter < IVP_MAX_PIERCINGS)
						{
							continue;
						}
						goto case IVP_MRC_ENDLESS_LOOP;
					}
				case IVP_MRC_ENDLESS_LOOP:
					{
						if (this.mindist_function == IVP_MF_PHANTOM ||
							this.mindist_status == IVP_MD_HULL_RECURSIVE)
						{
							return res;
						}
						mindist_rescue_push();
						return res;
					}
				default:
					throw ivp_fatal_error();
			}
		}
	}
}

public static unsafe partial class IVP_Compact_Ledge_Solver
{
	public static IVP_Compact_Edge* minimize_on_other_side(IVP_Compact_Edge* edge, in IVP_U_Point partner_os)
	{
		IVP_Compact_Ledge* c_ledge = edge->get_compact_ledge();

		int n_triangles = c_ledge->get_n_triangles();
		Span<byte> pierce_visited_array = stackalloc byte[n_triangles];

		pierce_visited_array.Clear();

		int pierce_idx = edge->get_triangle()->get_pierce_index();
		IVP_Compact_Triangle* pierced_tri = &c_ledge->get_first_triangle()[pierce_idx];

		IVP_Compact_Edge* F = pierced_tri->get_first_edge();

		while (true)
		{
			pierce_visited_array[F->get_triangle()->get_tri_index()] = 1;

			IVP_Unscaled_QR_Result qr = default;
			calc_unscaled_qr_vals_F_space(c_ledge, F, in partner_os, ref qr);

			IVP_Compact_Edge* e;
			int j;
			int moved = 0;
			for (e = F, j = 0; j < 3; e = e->get_next(), j++)
			{
				if (qr.checks[j] > 0.0f) continue;
				int tri_idx = e->get_opposite()->get_triangle()->get_tri_index();
				if (pierce_visited_array[tri_idx] != 0) continue;

				F = e->get_opposite();
				moved = 1;
				break;
			}
			if (moved == 0)
			{
				break;
			}
		}
		return F;
	}
}
