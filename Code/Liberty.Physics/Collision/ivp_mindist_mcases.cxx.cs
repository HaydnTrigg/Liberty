
using System;

namespace Liberty.Physics;

internal unsafe struct IVP_Leave_KK_Case
{
	public IVP_Compact_Edge* F;
	public IVP_Compact_Edge* P;
	public IVP_U_Point P_Fos;
	public IVP_Cache_Ledge_Point m_cache_P;
	public IVP_Cache_Ledge_Point m_cache_F;
	public IVP_U_Point H_Fos;
	public IVP_U_Point hesse_Fos;
}

public unsafe partial class IVP_Mindist_Minimize_Solver
{

	protected IVP_MRC_TYPE p_minimize_PF(IVP_Compact_Edge* P,
		IVP_Compact_Edge* F,
		IVP_Cache_Ledge_Point m_cache_P,
		IVP_Cache_Ledge_Point m_cache_F)
	{

		IVP_U_Point p_Fos = default;
		IVP_Compact_Ledge_Solver.calc_pos_other_space(P, m_cache_P, m_cache_F, ref p_Fos);

		IVP_Unscaled_QR_Result qr = default;
		IVP_Compact_Ledge* c_ledge = m_cache_F.get_compact_ledge();
		IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(c_ledge, F, in p_Fos, ref qr);

		if (qr.is_outside() == IVP_FALSE)
		{
			return p_minimize_Leave_PF(P, in p_Fos, F, m_cache_P, m_cache_F);
		}

		IVP_Compact_Edge* e;
		int j;

		IVP_DOUBLE found_minimal_dist = P_DOUBLE_MAX;
		IVP_Compact_Edge* min_edge = null;
		for (e = F, j = 0; j < 3; e = e->get_next(), j++)
		{
			IVP_DOUBLE dist = IVP_Compact_Ledge_Solver.calc_qlen_PK_K_space(in p_Fos, m_cache_F.get_compact_ledge(), e);
			if (dist < found_minimal_dist)
			{
				found_minimal_dist = dist;
				min_edge = e;
			}
		}
		return p_minimize_PK(P, min_edge, m_cache_P, m_cache_F);
	}

	protected IVP_MRC_TYPE p_minimize_BF(IVP_Cache_Ball m_cache_B, IVP_Compact_Edge* F,
		IVP_Cache_Ledge_Point m_cache_F)
	{

		IVP_U_Point p_Fos = default;
		ref readonly IVP_U_Point center_B = ref m_cache_B.cache_object.m_world_f_object.get_position();
		m_cache_F.clp_cache_object.transform_position_to_object_coords(in center_B, ref p_Fos);

		IVP_Unscaled_QR_Result qr = default;
		IVP_Compact_Ledge* c_ledge = m_cache_F.get_compact_ledge();
		IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(c_ledge, F, in p_Fos, ref qr);

		if (qr.is_outside() == IVP_FALSE)
		{
			IVP_U_Float_Point* F_O_os = IVP_Compact_Ledge_Solver.give_object_coords(F, m_cache_F);

			IVP_U_Point wHesse_vecF_os = default;
			IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(F, m_cache_F.get_compact_ledge(), ref wHesse_vecF_os);
			wHesse_vecF_os.normize();
			IVP_U_Point contact_plane = default;
			m_cache_F.get_object_cache().transform_vector_to_world_coords(in wHesse_vecF_os, ref contact_plane);
			mindist.contact_plane.set(in contact_plane);

			IVP_DOUBLE dist_plus_radius = p_Fos.dot_product(in wHesse_vecF_os) - wHesse_vecF_os.dot_product(in *F_O_os);
			m_cache_F.tmp.synapse.update_synapse(F, IVP_ST_TRIANGLE);
			if (dist_plus_radius < 0.0f)
			{
				m_cache_F.tmp.synapse.update_synapse(F, IVP_ST_BACKSIDE);
				this.pos_opposite_BacksideOs.set(in p_Fos);
				return IVP_MRC_BACKSIDE;
			}
			mindist.len_numerator = dist_plus_radius - mindist.sum_extra_radius;

			IVP_U_Float_Point diff_center = default;
			diff_center.subtract(in m_cache_B.cache_object.core_pos, in m_cache_F.get_object_cache().core_pos);
			mindist.contact_dot_diff_center = diff_center.dot_product(in mindist.contact_plane);
			return IVP_MRC_OK;
		}

		IVP_Compact_Edge* e;
		int j;

		IVP_DOUBLE found_minimal_dist = P_DOUBLE_MAX;
		IVP_Compact_Edge* min_edge = null;
		for (e = F, j = 0; j < 3; e = e->get_next(), j++)
		{
			IVP_DOUBLE dist = IVP_Compact_Ledge_Solver.calc_qlen_PK_K_space(in p_Fos, m_cache_F.get_compact_ledge(), e);
			if (dist < found_minimal_dist)
			{
				found_minimal_dist = dist;
				min_edge = e;
			}
		}
		return p_minimize_BK(m_cache_B, min_edge, m_cache_F);
	}

	protected IVP_MRC_TYPE p_minimize_Leave_PF(IVP_Compact_Edge* P, in IVP_U_Point P_Fos,
		IVP_Compact_Edge* F,
		IVP_Cache_Ledge_Point m_cache_P,
		IVP_Cache_Ledge_Point m_cache_F)
	{

		if (--P_Finish_Counter < 0)
		{
			if (check_loop_hash(IVP_ST_POINT, P, IVP_ST_TRIANGLE, F) != IVP_FALSE)
			{
				return IVP_MRC_ENDLESS_LOOP;
			}
		}

		IVP_U_Point hesse_vec_Pos = default;

		IVP_DOUBLE back_side_check_distance = 0.0f;
		{
			IVP_U_Point wHesse_vecF_Fos = default;
			IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(F, m_cache_F.get_compact_ledge(), ref wHesse_vecF_Fos);
			wHesse_vecF_Fos.fast_normize();
			IVP_U_Point hesse_vec_ws = default;
			m_cache_F.get_object_cache().transform_vector_to_world_coords(in wHesse_vecF_Fos, ref hesse_vec_ws);
			m_cache_P.get_object_cache().transform_vector_to_object_coords(in hesse_vec_ws, ref hesse_vec_Pos);

			IVP_U_Float_Point* F_O_Fos = IVP_Compact_Ledge_Solver.give_object_coords(F, m_cache_F);
			mindist.len_numerator = wHesse_vecF_Fos.dot_product(in P_Fos) - wHesse_vecF_Fos.dot_product(in *F_O_Fos);
			mindist.contact_plane.set(in hesse_vec_ws);

			if (mindist.len_numerator < back_side_check_distance)
			{
				hesse_vec_Pos.mult(-1.0f);
			}

			mindist.len_numerator -= mindist.sum_extra_radius;

			IVP_U_Float_Point diff_center = default;
			diff_center.subtract(in m_cache_P.get_object_cache().core_pos, in m_cache_F.get_object_cache().core_pos);
			mindist.contact_dot_diff_center = diff_center.dot_product(in mindist.contact_plane);
		}

		IVP_DOUBLE min_d_pos = 0.0f;
		IVP_Compact_Edge* min_edge = null;
		{
			IVP_Compact_Poly_Point* we = IVP_Compact_Ledge_Solver.give_object_coords(P, m_cache_P);

			IVP_Compact_Edge* Pm = P->get_prev();
			IVP_Compact_Edge* e = Pm->get_opposite()->get_prev();

			for (; ; e = e->get_opposite()->get_prev())
			{
				IVP_Compact_Poly_Point* wenext = IVP_Compact_Ledge_Solver.give_object_coords(e, m_cache_P);
				IVP_U_Point vec_Pos = default;

				vec_Pos.subtract(in *wenext, in *we);
				IVP_DOUBLE dist = hesse_vec_Pos.dot_product(in vec_Pos);
				if (dist < 0)
				{
					IVP_DOUBLE e_qlen = vec_Pos.quad_length();
					dist *= IVP_Inline_Math.isqrt_float(e_qlen);
					if (dist < min_d_pos)
					{
						min_edge = e;
						min_d_pos = dist;
					}
				}
				if (e == Pm) break;
			}
		}
		if (min_edge == null)
		{

			m_cache_P.tmp.synapse.update_synapse(P, IVP_ST_POINT);
			m_cache_F.tmp.synapse.update_synapse(F, IVP_ST_TRIANGLE);

			if (mindist.len_numerator + mindist.sum_extra_radius < back_side_check_distance)
			{
				this.pos_opposite_BacksideOs.set(in P_Fos);
				m_cache_F.tmp.synapse.update_synapse(F, IVP_ST_BACKSIDE);
				return IVP_MRC_BACKSIDE;
			}
			return IVP_MRC_OK;
		}

		IVP_Compact_Edge* P2 = min_edge;

		IVP_Unscaled_QR_Result qr = default;
		IVP_U_Point P2_Fos = default;
		IVP_Compact_Ledge_Solver.calc_pos_other_space(P2, m_cache_P, m_cache_F, ref P2_Fos);
		IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(F->get_compact_ledge(), F, in P2_Fos, ref qr);

		if (qr.is_outside() == IVP_FALSE)
		{
			return p_minimize_Leave_PF(P2, in P2_Fos, F, m_cache_P, m_cache_F);
		}

		int violated_q_rs = 0;
		{
			for (int j = 0; j < 3; j++)
			{
				if (qr.checks[j] >= 0) continue;
				violated_q_rs++;
			}
		}
		if (violated_q_rs == 1)
		{
			int j;
			IVP_Compact_Edge* e;
			for (e = F, j = 0; j < 3; e = e->get_next(), j++)
			{
				if (qr.checks[j] >= 0) continue;
				return p_minimize_KK(min_edge, e, m_cache_P, m_cache_F);
			}
		}
		IVP_Compact_Edge* best_edge = null;
		IVP_DOUBLE best_len = P_DOUBLE_MAX;
		{
			int j;
			IVP_Compact_Edge* e;
			for (e = F, j = 0; j < 3; e = e->get_next(), j++)
			{
				if (qr.checks[j] > 0) continue;
				IVP_DOUBLE len = IVP_Compact_Ledge_Solver.calc_qlen_KK(min_edge, e, m_cache_P, m_cache_F);
				if (len < best_len)
				{
					best_len = len;
					best_edge = e;
				}
			}
		}
		return p_minimize_KK(min_edge, best_edge, m_cache_P, m_cache_F);
	}

	protected IVP_MRC_TYPE p_minimize_KK(IVP_Compact_Edge* K, IVP_Compact_Edge* L,
		IVP_Cache_Ledge_Point m_cache_K,
		IVP_Cache_Ledge_Point m_cache_L)
	{

		IVP_KK_Input kkin = new IVP_KK_Input(K, L, m_cache_K, m_cache_L);
		IVP_Unscaled_KK_Result kkr = default;
		IVP_Compact_Ledge_Solver.calc_unscaled_KK_vals(kkin, ref kkr);

		if (kkr.is_outside_L() == IVP_FALSE)
		{
			if (kkr.checks_K[0] < 0.0f)
			{
				return p_minimize_PK(K, L, m_cache_K, m_cache_L);
			}
			if (kkr.checks_K[1] < 0.0f)
			{
				return p_minimize_PK(K->get_next(), L, m_cache_K, m_cache_L);
			}
			return p_minimize_Leave_KK(K, L, kkin, in kkr, m_cache_K, m_cache_L);
		}

		if (kkr.is_outside_K() == IVP_FALSE)
		{
			sort_synapses(m_cache_L.tmp.synapse, m_cache_K.tmp.synapse);

			if (kkr.checks_L[0] < 0.0f)
			{
				return p_minimize_PK(L, K, m_cache_L, m_cache_K);
			}
			else
			{
				return p_minimize_PK(L->get_next(), K, m_cache_L, m_cache_K);
			}
		}

		IVP_Compact_Edge* pkp, plp, plm, pkm;
		if (kkr.checks_K[0] < kkr.checks_K[1])
		{
			pkp = K;
			pkm = K->get_next();
		}
		else
		{
			pkp = K->get_next();
			pkm = K;
		}
		if (kkr.checks_L[0] < kkr.checks_L[1])
		{
			plp = L;
			plm = L->get_next();
		}
		else
		{
			plp = L->get_next();
			plm = L;
		}

		IVP_U_Point pkp_Los = default;
		IVP_Compact_Ledge_Solver.calc_pos_other_space(pkp, m_cache_K, m_cache_L, ref pkp_Los);
		IVP_Unscaled_S_Result sr_kL = default;
		IVP_Compact_Ledge_Solver.calc_unscaled_s_val_K_space(m_cache_L.get_compact_ledge(), L, in pkp_Los, ref sr_kL);

		if (sr_kL.is_outside() == IVP_FALSE)
		{
			return p_minimize_PK(pkp, L, m_cache_K, m_cache_L);
		}

		IVP_U_Point plp_Kos = default;
		IVP_Compact_Ledge_Solver.calc_pos_other_space(plp, m_cache_L, m_cache_K, ref plp_Kos);
		IVP_Unscaled_S_Result sr_lK = default;
		IVP_Compact_Ledge_Solver.calc_unscaled_s_val_K_space(m_cache_K.get_compact_ledge(), K, in plp_Kos, ref sr_lK);

		if (sr_lK.is_outside() == IVP_FALSE)
		{
			sort_synapses(m_cache_L.tmp.synapse, m_cache_K.tmp.synapse);
			return p_minimize_PK(plp, K, m_cache_L, m_cache_K);
		}

		if (sr_kL.checks[0] * kkr.checks_L[0] < 0.0f)
		{
			return p_minimize_PP(pkp, plm, m_cache_K, m_cache_L);
		}

		if (sr_lK.checks[0] * kkr.checks_K[0] < 0.0f)
		{
			sort_synapses(m_cache_L.tmp.synapse, m_cache_K.tmp.synapse);
			return p_minimize_PP(plp, pkm, m_cache_L, m_cache_K);
		}

		return p_minimize_PP(pkp, plp, m_cache_K, m_cache_L);
	}

	protected IVP_MRC_TYPE p_minimize_Leave_KK(IVP_Compact_Edge* K, IVP_Compact_Edge* L,
		IVP_KK_Input kkin, in IVP_Unscaled_KK_Result kkr,
		IVP_Cache_Ledge_Point m_cache_K,
		IVP_Cache_Ledge_Point m_cache_L)
	{
		if (--P_Finish_Counter < 0)
		{
			if (check_loop_hash(IVP_ST_EDGE, K, IVP_ST_EDGE, L) != IVP_FALSE)
			{
				return IVP_MRC_ENDLESS_LOOP;
			}
		}

		IVP_U_Point H_Kos = default;
		IVP_U_Point H_Los = default;
		IVP_U_Point H_ws = default;

		int side;
		{
			IVP_U_Point diff_l_k = default;
			diff_l_k.subtract(in *kkin.L_Los[0], in kkin.K_Los[0]);

			IVP_FLOAT val = diff_l_k.dot_product(in kkin.cross_KL_Los);
			IVP_DOUBLE HH = kkin.cross_KL_Los.quad_length();

			side = (int)(BitConverter.SingleToUInt32Bits(val) >> 31);

			IVP_DOUBLE iHQ = IVP_Fast_Math.isqrt(HH, 3);

			H_Los.set(in kkin.cross_KL_Los);

			m_cache_L.get_object_cache().transform_vector_to_world_coords(in H_Los, ref H_ws);
			m_cache_K.get_object_cache().transform_vector_to_object_coords(in H_ws, ref H_Kos);

			mindist.len_numerator = IVP_Inline_Math.fabsd(val * iHQ);
			mindist.len_numerator -= mindist.sum_extra_radius;
			mindist.contact_plane.set_multiple(in H_ws, (side - 0.5f) * 2.0f * iHQ);

			IVP_U_Float_Point diff_center = default;
			diff_center.subtract(in m_cache_K.get_object_cache().core_pos, in m_cache_L.get_object_cache().core_pos);
			mindist.contact_dot_diff_center = diff_center.dot_product(in mindist.contact_plane);
		}

		Span<IVP_BOOL> reverse_side_check = stackalloc IVP_BOOL[4];
		IVP_Array4<IVP_Leave_KK_Case> cases = default;
		IVP_Array2<IVP_U_Point> L_Kos = default;
		IVP_Compact_Ledge_Solver.transform_pos_other_space(in *kkin.L_Los[0], m_cache_L, m_cache_K, ref L_Kos[0]);
		IVP_Compact_Ledge_Solver.transform_pos_other_space(in *kkin.L_Los[1], m_cache_L, m_cache_K, ref L_Kos[1]);
		{
			cases[0].F = K->get_opposite();
			cases[0].P = kkin.L;
			cases[0].P_Fos = L_Kos[0];
			cases[0].m_cache_F = m_cache_K;
			cases[0].m_cache_P = m_cache_L;
			cases[0].H_Fos = H_Kos;

			cases[1].F = K;
			cases[1].P = kkin.L->get_opposite();
			cases[1].P_Fos = L_Kos[1];
			cases[1].m_cache_F = m_cache_K;
			cases[1].m_cache_P = m_cache_L;
			cases[1].H_Fos = H_Kos;

			cases[2].F = L->get_opposite();
			cases[2].P = kkin.K;
			cases[2].P_Fos = kkin.K_Los[0];
			cases[2].m_cache_F = m_cache_L;
			cases[2].m_cache_P = m_cache_K;
			cases[2].H_Fos = H_Los;

			cases[3].F = L;
			cases[3].P = kkin.K->get_opposite();
			cases[3].P_Fos = kkin.K_Los[1];
			cases[3].m_cache_F = m_cache_L;
			cases[3].m_cache_P = m_cache_K;
			cases[3].H_Fos = H_Los;
		}
		{
			for (int i = 0; i <= 3; i++)
			{
				ref IVP_Leave_KK_Case c = ref cases[i];
				IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(c.F, c.F->get_compact_ledge(), ref c.hesse_Fos);
				IVP_FLOAT side_check_dist = c.H_Fos.dot_product(in c.hesse_Fos);
				int reverse = (int)(BitConverter.SingleToUInt32Bits(side_check_dist) >> 31);
				reverse ^= (i >> 1) ^ side;
				reverse_side_check[i] = (IVP_BOOL)reverse;
			}
		}

		IVP_DOUBLE min_grad_pos = -P_DOUBLE_RES * 4;
		IVP_Compact_Edge* min_edge = null;
		IVP_Compact_Edge* min_plane = null;
		IVP_Cache_Ledge_Point min_edge_m_cache = null;
		IVP_Cache_Ledge_Point min_plane_m_cache = null;
		IVP_Unscaled_QR_Result min_qr = default;
		{
			for (int i = 0; i <= 3; i++)
			{
				ref IVP_Leave_KK_Case cF = ref cases[i];
				ref IVP_Leave_KK_Case ce = ref cases[(i ^ side) ^ (int)reverse_side_check[i]];
				IVP_DOUBLE delta_h2;
				IVP_U_Point e_dir_Fos = default;
				{
					ref IVP_Leave_KK_Case ce2 = ref cases[i ^ side];
					ref IVP_Leave_KK_Case ce2_next = ref cases[1 ^ (i ^ side)];

					e_dir_Fos.subtract(in ce2.P_Fos, in ce2_next.P_Fos);
					delta_h2 = e_dir_Fos.dot_product(in cF.hesse_Fos);
				}

				if (delta_h2 >= 0.0f) continue;

				IVP_DOUBLE inv_hesse_real_length = IVP_Inline_Math.isqrt_float(cF.hesse_Fos.quad_length());
				IVP_DOUBLE grad = delta_h2 * IVP_Inline_Math.isqrt_float(e_dir_Fos.quad_length());
				grad *= inv_hesse_real_length;
				if (grad < min_grad_pos)
				{

					IVP_Unscaled_QR_Result qr = default;
					IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(cF.m_cache_F.get_compact_ledge(), cF.F, in ce.P_Fos, ref qr);

					if (qr.checks[0] > 0.0f)
					{
						min_grad_pos = grad;
						min_edge = ce.P;
						min_edge_m_cache = ce.m_cache_P;
						min_plane = cF.F;
						min_plane_m_cache = cF.m_cache_F;
						min_qr = qr;
					}
					else
					{
					}
				}
			}
		}
		if (min_edge == null)
		{
			m_cache_K.tmp.synapse.update_synapse(K, IVP_ST_EDGE);
			m_cache_L.tmp.synapse.update_synapse(L, IVP_ST_EDGE);

			if ((int)reverse_side_check[0] + (int)reverse_side_check[1] == (int)IVP_TRUE + (int)IVP_TRUE)
			{
				m_cache_K.tmp.synapse.update_synapse(K, IVP_ST_BACKSIDE);
				m_cache_L.tmp.synapse.update_synapse(L, IVP_ST_TRIANGLE);
				IVP_DOUBLE sl = kkr.checks_L[0] / (kkr.checks_L[0] + kkr.checks_L[1]);
				this.pos_opposite_BacksideOs.set_interpolate(in L_Kos[0], in L_Kos[1], sl);
				return IVP_MRC_BACKSIDE;
			}
			if ((int)reverse_side_check[2] + (int)reverse_side_check[3] == (int)IVP_TRUE + (int)IVP_TRUE)
			{
				m_cache_K.tmp.synapse.update_synapse(K, IVP_ST_TRIANGLE);
				IVP_DOUBLE sk = kkr.checks_K[0] / (kkr.checks_K[0] + kkr.checks_K[1]);
				this.pos_opposite_BacksideOs.set_interpolate(in kkin.K_Los[0], in kkin.K_Los[1], sk);
				m_cache_L.tmp.synapse.update_synapse(L, IVP_ST_BACKSIDE);
				return IVP_MRC_BACKSIDE;
			}
			return IVP_MRC_OK;
		}

		sort_synapses(min_edge_m_cache.tmp.synapse, min_plane_m_cache.tmp.synapse);

		{
			if (min_qr.is_outside() == IVP_FALSE)
			{
				IVP_U_Point edge_Fos = default;
				IVP_Compact_Ledge_Solver.calc_pos_other_space(min_edge, min_edge_m_cache, min_plane_m_cache, ref edge_Fos);
				return p_minimize_Leave_PF(min_edge, in edge_Fos, min_plane, min_edge_m_cache, min_plane_m_cache);
			}

			if (min_qr.checks[2] >= 0.0f)
			{
				return p_minimize_KK(min_edge, min_plane->get_next(), min_edge_m_cache, min_plane_m_cache);
			}

			if (min_qr.checks[1] >= 0.0f)
			{
				return p_minimize_KK(min_edge, min_plane->get_prev(), min_edge_m_cache, min_plane_m_cache);
			}
		}
		{
			IVP_DOUBLE dist_next = IVP_Compact_Ledge_Solver.calc_qlen_KK(min_edge, min_plane->get_next(), min_edge_m_cache, min_plane_m_cache);
			IVP_DOUBLE dist_prev = IVP_Compact_Ledge_Solver.calc_qlen_KK(min_edge, min_plane->get_prev()->get_opposite(), min_edge_m_cache, min_plane_m_cache);

			if (dist_next > dist_prev)
			{
				return p_minimize_KK(min_edge, min_plane->get_prev(), min_edge_m_cache, min_plane_m_cache);
			}
			else
			{
				return p_minimize_KK(min_edge, min_plane->get_next(), min_edge_m_cache, min_plane_m_cache);
			}
		}
	}

	protected IVP_MRC_TYPE p_minimize_BP(IVP_Cache_Ball m_cache_ball, IVP_Compact_Edge* P, IVP_Cache_Ledge_Point m_cache_P)
	{
		if (--P_Finish_Counter < 0)
		{
			if (check_loop_hash(IVP_ST_BALL, null, IVP_ST_POINT, P) != IVP_FALSE)
			{
				return IVP_MRC_ENDLESS_LOOP;
			}
		}

		IVP_U_Point center_ball_Pmos = default;

		IVP_U_Point p_ws = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(P, m_cache_P, ref p_ws);
		ref readonly IVP_U_Point center_b_ws = ref m_cache_ball.cache_object.m_world_f_object.get_position();
		m_cache_P.get_object_cache().transform_position_to_object_coords(in center_b_ws, ref center_ball_Pmos);

		IVP_U_Point contact_plane = default;
		contact_plane.subtract(in center_b_ws, in p_ws);
		IVP_DOUBLE dist_plus_radius = contact_plane.real_length_plus_normize();
		mindist.contact_plane.set(in contact_plane);

		mindist.len_numerator = dist_plus_radius - mindist.sum_extra_radius;

		IVP_U_Float_Point diff_center = default;
		diff_center.subtract(in m_cache_ball.cache_object.core_pos, in m_cache_P.get_object_cache().core_pos);
		mindist.contact_dot_diff_center = diff_center.dot_product(in mindist.contact_plane);
		IVP_DOUBLE s_grad_max = 0;

		IVP_Compact_Edge* Kmax = null;

		{
			IVP_Compact_Edge* Pm = P;
			IVP_U_Float_Point* Pm_Pmos = IVP_Compact_Ledge_Solver.give_object_coords(Pm, m_cache_P);

			IVP_U_Point Pm_P_Pmos = default;
			Pm_P_Pmos.subtract(in center_ball_Pmos, in *Pm_Pmos);

			IVP_DOUBLE dist = Pm_P_Pmos.dot_product(in *Pm_Pmos);

			Pm = Pm->get_prev();
			IVP_Compact_Edge* e = Pm->get_opposite()->get_prev();

			for (; ; e = e->get_opposite()->get_prev())
			{
				IVP_U_Float_Point* tp_next_os = IVP_Compact_Ledge_Solver.give_object_coords(e, m_cache_P);
				IVP_DOUBLE grad = Pm_P_Pmos.dot_product(in *tp_next_os) - dist;
				if (grad > 0)
				{
					IVP_DOUBLE i_len = IVP_Inline_Math.isqrt_float(tp_next_os->quad_distance_to(in *Pm_Pmos));
					grad *= i_len;
					if (grad > s_grad_max)
					{
						s_grad_max = grad;
						Kmax = e;
					}
				}
				if (e == Pm) break;
			}
		}

		if (Kmax == null)
		{
			m_cache_P.tmp.synapse.update_synapse(P, IVP_ST_POINT);
			return IVP_MRC_OK;
		}
		IVP_Unscaled_S_Result sr = default;
		IVP_Compact_Ledge_Solver.calc_unscaled_s_val_K_space(m_cache_P.get_compact_ledge(), Kmax, in center_ball_Pmos, ref sr);
		if (sr.checks[1] <= 0)
		{
			m_cache_P.tmp.synapse.update_synapse(P, IVP_ST_POINT);
			return IVP_MRC_OK;
		}

		if (sr.checks[0] < 0)
		{
			return p_minimize_BP(m_cache_ball, Kmax, m_cache_P);
		}
		return p_minimize_BK(m_cache_ball, Kmax, m_cache_P);
	}

	protected IVP_MRC_TYPE p_minimize_PP(IVP_Compact_Edge* A, IVP_Compact_Edge* B,
		IVP_Cache_Ledge_Point m_cache_A,
		IVP_Cache_Ledge_Point m_cache_B)
	{

		if (--P_Finish_Counter < 0)
		{
			if (check_loop_hash(IVP_ST_POINT, A, IVP_ST_POINT, B) != IVP_FALSE)
			{
				return IVP_MRC_ENDLESS_LOOP;
			}
		}

		IVP_Compact_Edge** Point = stackalloc IVP_Compact_Edge*[2];
		Point[0] = A; Point[1] = B;

		IVP_U_Point* points_ws = stackalloc IVP_U_Point[2];
		IVP_Compact_Ledge_Solver.give_world_coords_AT(A, m_cache_A, ref points_ws[0]);
		IVP_Compact_Ledge_Solver.give_world_coords_AT(B, m_cache_B, ref points_ws[1]);

		IVP_U_Point* point_other_os = stackalloc IVP_U_Point[2];
		m_cache_B.get_object_cache().transform_position_to_object_coords(in points_ws[0], ref point_other_os[0]);
		m_cache_A.get_object_cache().transform_position_to_object_coords(in points_ws[1], ref point_other_os[1]);

		{
			IVP_DOUBLE qlen = points_ws[0].quad_distance_to(in points_ws[1]);
			if (qlen > P_DOUBLE_RES)
			{
				IVP_DOUBLE inv_len = IVP_Fast_Math.isqrt(qlen, 3);
				mindist.len_numerator = qlen * inv_len - mindist.sum_extra_radius;
				mindist.contact_plane.inline_subtract_and_mult(in points_ws[0], in points_ws[1], inv_len);
			}
			else
			{
				return IVP_MRC_ENDLESS_LOOP;
			}

			IVP_U_Float_Point diff_center = default;
			diff_center.subtract(in m_cache_A.get_object_cache().core_pos, in m_cache_B.get_object_cache().core_pos);
			mindist.contact_dot_diff_center = diff_center.dot_product(in mindist.contact_plane);
		}

		IVP_Array2<IVP_Cache_Ledge_Point> m_cache = default;
		m_cache[0] = m_cache_A; m_cache[1] = m_cache_B;
		IVP_DOUBLE s_grad_max = 0.0f;

		IVP_U_Point* P_Pmos_max = null;
		IVP_Compact_Edge* Kmax = null;
		IVP_Compact_Edge* Pmax = null;
		IVP_Cache_Ledge_Point m_cache_K_max = null;
		IVP_Cache_Ledge_Point m_cache_P_max = null;

		for (int ip = 1; ip >= 0; ip--)
		{
			IVP_Cache_Ledge_Point m_cache_Pm = m_cache[1 - ip];

			IVP_U_Point* P_Pmos = &point_other_os[ip];
			IVP_Compact_Edge* Pm = Point[1 - ip];
			IVP_U_Float_Point* Pm_Pmos = IVP_Compact_Ledge_Solver.give_object_coords(Pm, m_cache_Pm);
			IVP_U_Point Pm_P_Pmos = default;
			Pm_P_Pmos.subtract(in *P_Pmos, in *Pm_Pmos);

			IVP_DOUBLE dist = Pm_P_Pmos.dot_product(in *Pm_Pmos);

			Pm = Pm->get_prev();

			IVP_Compact_Edge* e = Pm->get_opposite()->get_prev();

			for (; ; e = e->get_opposite()->get_prev())
			{
				IVP_U_Float_Point* tp_next_os = IVP_Compact_Ledge_Solver.give_object_coords(e, m_cache_Pm);
				IVP_DOUBLE grad = Pm_P_Pmos.dot_product(in *tp_next_os) - dist;
				if (grad > 0)
				{
					IVP_DOUBLE i_len = IVP_Inline_Math.isqrt_float(tp_next_os->quad_distance_to(in *Pm_Pmos));
					grad *= i_len;
					if (grad > s_grad_max)
					{
						P_Pmos_max = P_Pmos;
						s_grad_max = grad;
						Kmax = e;
						Pmax = Point[ip];
						m_cache_K_max = m_cache_Pm;
						m_cache_P_max = m_cache[ip];
					}
				}
				if (e == Pm) break;
			}
		}

		if (Kmax == null)
		{
			m_cache_A.tmp.synapse.update_synapse(A, IVP_ST_POINT);
			m_cache_B.tmp.synapse.update_synapse(B, IVP_ST_POINT);

			return IVP_MRC_OK;
		}

		IVP_Unscaled_S_Result sr = default;
		IVP_Compact_Ledge_Solver.calc_unscaled_s_val_K_space(m_cache_K_max.get_compact_ledge(), Kmax, in *P_Pmos_max, ref sr);
		if (sr.checks[1] <= 0)
		{
			m_cache_A.tmp.synapse.update_synapse(A, IVP_ST_POINT);
			m_cache_B.tmp.synapse.update_synapse(B, IVP_ST_POINT);

			return IVP_MRC_OK;
		}

		if (sr.checks[0] < 0.0f)
		{
			sort_synapses(m_cache_K_max.tmp.synapse, m_cache_P_max.tmp.synapse);
			return p_minimize_PP(Kmax, Pmax, m_cache_K_max, m_cache_P_max);
		}

		sort_synapses(m_cache_P_max.tmp.synapse, m_cache_K_max.tmp.synapse);
		return p_minimize_Leave_PK(Pmax, Kmax, m_cache_P_max, m_cache_K_max);
	}

	protected IVP_MRC_TYPE p_minimize_BK(IVP_Cache_Ball m_cache_B, IVP_Compact_Edge* K,
		IVP_Cache_Ledge_Point m_cache_K)
	{
		IVP_U_Point P_Kos = default;
		{
			ref readonly IVP_U_Point wP = ref m_cache_B.cache_object.m_world_f_object.get_position();
			m_cache_K.get_object_cache().transform_position_to_object_coords(in wP, ref P_Kos);
		}

		IVP_Unscaled_S_Result sr = default;
		IVP_Compact_Ledge_Solver.calc_unscaled_s_val_K_space(m_cache_K.get_compact_ledge(), K, in P_Kos, ref sr);

		if (sr.checks[0] < 0.0f)
		{
			return p_minimize_BP(m_cache_B, K, m_cache_K);
		}

		if (sr.checks[1] < 0.0f)
		{
			return p_minimize_BP(m_cache_B, K->get_next(), m_cache_K);
		}
		return p_minimize_Leave_BK(m_cache_B, K, m_cache_K);
	}

	protected IVP_MRC_TYPE p_minimize_Leave_BK(IVP_Cache_Ball m_cache_ball, IVP_Compact_Edge* K,
		IVP_Cache_Ledge_Point m_cache_K)
	{
		if (--P_Finish_Counter < 0)
		{
			if (check_loop_hash(IVP_ST_BALL, null, IVP_ST_EDGE, K) != IVP_FALSE)
			{
				return IVP_MRC_ENDLESS_LOOP;
			}
		}

		IVP_U_Point p_ks = default;
		{
			ref readonly IVP_U_Point p_ws = ref m_cache_ball.cache_object.m_world_f_object.get_position();
			m_cache_K.get_object_cache().transform_position_to_object_coords(in p_ws, ref p_ks);
		}

		IVP_U_Float_Point* k_start_os = IVP_Compact_Ledge_Solver.give_object_coords(K, m_cache_K);
		IVP_U_Float_Point* k_next_os = IVP_Compact_Ledge_Solver.give_object_coords(K->get_next(), m_cache_K);
		IVP_U_Float_Point* k_tri_os = IVP_Compact_Ledge_Solver.give_object_coords(K->get_prev(), m_cache_K);
		IVP_U_Float_Point* k_oppo_tri_os = IVP_Compact_Ledge_Solver.give_object_coords(K->get_opposite()->get_prev(), m_cache_K);

		IVP_U_Point vec_K_ks = default; vec_K_ks.subtract(in *k_next_os, in *k_start_os);

		IVP_U_Point vec_K_P = default; vec_K_P.subtract(in p_ks, in *k_start_os);

		IVP_U_Point vec_K_tri = default; vec_K_tri.subtract(in *k_tri_os, in *k_start_os);
		IVP_U_Point vec_K_oppo_tri = default; vec_K_oppo_tri.subtract(in *k_oppo_tri_os, in *k_start_os);

		IVP_U_Point hesse_tri_os = default; hesse_tri_os.calc_cross_product(in vec_K_ks, in vec_K_tri);
		IVP_U_Point hesse_oppo_tri_os = default; hesse_oppo_tri_os.calc_cross_product(in vec_K_oppo_tri, in vec_K_ks);

		Span<IVP_DOUBLE> vert = stackalloc IVP_DOUBLE[2];
		vert[0] = vec_K_P.dot_product(in hesse_tri_os);
		vert[1] = vec_K_P.dot_product(in hesse_oppo_tri_os);

		IVP_Unscaled_QR_Result qr0 = default, qr1 = default;
		IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(m_cache_K.get_compact_ledge(), K, in p_ks, ref qr0);
		IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(m_cache_K.get_compact_ledge(), K->get_opposite(), in p_ks, ref qr1);

		if (qr0.checks[0] > 0.0f)
		{
			if (qr1.checks[0] > 0.0f)
			{
				if (vert[1] > 0)
				{
					return p_minimize_BF(m_cache_ball, K->get_opposite(), m_cache_K);
				}
			}
			return p_minimize_BF(m_cache_ball, K, m_cache_K);
		}

		if (qr1.checks[0] > 0.0f)
		{
			return p_minimize_BF(m_cache_ball, K->get_opposite(), m_cache_K);
		}

		if (vert[0] < -P_DOUBLE_EPS && vert[1] < -P_DOUBLE_EPS)
		{
			this.pos_opposite_BacksideOs.set(in p_ks);
			m_cache_K.tmp.synapse.update_synapse(K, IVP_ST_BACKSIDE);
			return IVP_MRC_BACKSIDE;
		}

		IVP_U_Point Lot2 = default;
		Lot2.calc_cross_product(in vec_K_ks, in vec_K_P);

		IVP_DOUBLE iqK_len = 1.0f / vec_K_ks.quad_length();
		IVP_DOUBLE qdist = Lot2.quad_length() * iqK_len;
		IVP_DOUBLE inv_len = IVP_Inline_Math.isqrt_double(qdist);
		mindist.len_numerator = qdist * inv_len - mindist.sum_extra_radius;

		Lot2.calc_cross_product(in vec_K_ks, in Lot2);

		m_cache_K.get_object_cache().transform_vector_to_world_coords(in Lot2, ref Lot2);

		mindist.contact_plane.set_multiple(in Lot2, -inv_len * iqK_len);

		IVP_U_Float_Point diff_center = default;
		diff_center.subtract(in m_cache_ball.cache_object.core_pos, in m_cache_K.get_object_cache().core_pos);
		mindist.contact_dot_diff_center = diff_center.dot_product(in mindist.contact_plane);

		m_cache_K.tmp.synapse.update_synapse(K, IVP_ST_EDGE);

		return IVP_MRC_OK;
	}

	protected IVP_MRC_TYPE p_minimize_PK(IVP_Compact_Edge* P, IVP_Compact_Edge* K,
		IVP_Cache_Ledge_Point m_cache_P,
		IVP_Cache_Ledge_Point m_cache_K)
	{
		IVP_U_Point P_Kos = default;
		IVP_Compact_Ledge_Solver.calc_pos_other_space(P, m_cache_P, m_cache_K, ref P_Kos);

		IVP_Unscaled_S_Result sr = default;
		IVP_Compact_Ledge_Solver.calc_unscaled_s_val_K_space(m_cache_K.get_compact_ledge(), K, in P_Kos, ref sr);

		if (sr.checks[0] < 0.0f)
		{
			return p_minimize_PP(P, K, m_cache_P, m_cache_K);
		}
		if (sr.checks[1] < 0.0f)
		{
			return p_minimize_PP(P, K->get_next(), m_cache_P, m_cache_K);
		}
		return p_minimize_Leave_PK(P, K, m_cache_P, m_cache_K);
	}

	protected IVP_MRC_TYPE p_minimize_Leave_PK(IVP_Compact_Edge* P, IVP_Compact_Edge* K,
		IVP_Cache_Ledge_Point m_cache_P,
		IVP_Cache_Ledge_Point m_cache_K)
	{
		if (--P_Finish_Counter < 0)
		{
			if (check_loop_hash(IVP_ST_POINT, P, IVP_ST_EDGE, K) != IVP_FALSE)
			{
				return IVP_MRC_ENDLESS_LOOP;
			}
		}

		IVP_U_Point p_ks = default;
		IVP_Compact_Ledge_Solver.calc_pos_other_space(P, m_cache_P, m_cache_K, ref p_ks);

		IVP_U_Float_Point* k_start_os = IVP_Compact_Ledge_Solver.give_object_coords(K, m_cache_K);
		IVP_U_Float_Point* k_next_os = IVP_Compact_Ledge_Solver.give_object_coords(K->get_next(), m_cache_K);
		IVP_U_Float_Point* k_tri_os = IVP_Compact_Ledge_Solver.give_object_coords(K->get_prev(), m_cache_K);
		IVP_U_Float_Point* k_oppo_tri_os = IVP_Compact_Ledge_Solver.give_object_coords(K->get_opposite()->get_prev(), m_cache_K);

		IVP_U_Point vec_K_ks = default; vec_K_ks.subtract(in *k_next_os, in *k_start_os);

		IVP_U_Point vec_K_P = default; vec_K_P.subtract(in p_ks, in *k_start_os);

		IVP_U_Point vec_K_tri = default; vec_K_tri.subtract(in *k_tri_os, in *k_start_os);
		IVP_U_Point vec_K_oppo_tri = default; vec_K_oppo_tri.subtract(in *k_oppo_tri_os, in *k_start_os);

		{
		}

		IVP_U_Point hesse_tri_os = default; hesse_tri_os.calc_cross_product(in vec_K_ks, in vec_K_tri);
		IVP_U_Point hesse_oppo_tri_os = default; hesse_oppo_tri_os.calc_cross_product(in vec_K_oppo_tri, in vec_K_ks);

		Span<IVP_DOUBLE> vert = stackalloc IVP_DOUBLE[2];
		vert[0] = vec_K_P.dot_product(in hesse_tri_os);
		vert[1] = vec_K_P.dot_product(in hesse_oppo_tri_os);

		IVP_Unscaled_QR_Result qr0 = default, qr1 = default;
		IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(m_cache_K.get_compact_ledge(), K, in p_ks, ref qr0);
		IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(m_cache_K.get_compact_ledge(), K->get_opposite(), in p_ks, ref qr1);

		if (qr0.checks[0] > 0.0f)
		{
			if (qr1.checks[0] > 0.0f)
			{
				if (vert[1] > 0)
				{
					return p_minimize_PF(P, K->get_opposite(), m_cache_P, m_cache_K);
				}
			}
			return p_minimize_PF(P, K, m_cache_P, m_cache_K);
		}

		if (qr1.checks[0] > 0.0f)
		{
			return p_minimize_PF(P, K->get_opposite(), m_cache_P, m_cache_K);
		}

		if (vert[0] < 0 && vert[1] < 0)
		{
			m_cache_P.tmp.synapse.update_synapse(P, IVP_ST_POINT);
			m_cache_K.tmp.synapse.update_synapse(K, IVP_ST_BACKSIDE);
			this.pos_opposite_BacksideOs.set(in p_ks);
			return IVP_MRC_BACKSIDE;
		}

		IVP_U_Point Lot2 = default;
		IVP_DOUBLE qlen;
		{

			Lot2.calc_cross_product(in vec_K_ks, in vec_K_P);

			IVP_DOUBLE iqK_len = 1.0f / vec_K_ks.quad_length();
			qlen = Lot2.quad_length() * iqK_len;
			if (qlen > P_DOUBLE_EPS)
			{
				IVP_DOUBLE inv_len = IVP_Inline_Math.isqrt_double(qlen);
				mindist.len_numerator = qlen * inv_len - mindist.sum_extra_radius;
				Lot2.calc_cross_product(in vec_K_ks, in Lot2);
				m_cache_K.get_object_cache().transform_vector_to_world_coords(in Lot2, ref Lot2);
				mindist.contact_plane.set_multiple(in Lot2, -inv_len * iqK_len);
			}
			else
			{
				mindist.len_numerator = -mindist.sum_extra_radius;
				IVP_U_Point orth = default; orth.calc_an_orthogonal(in vec_K_ks);
				orth.normize();
				mindist.contact_plane.set(in orth);
			}

			IVP_U_Float_Point diff_center = default;
			diff_center.subtract(in m_cache_P.get_object_cache().core_pos, in m_cache_K.get_object_cache().core_pos);
			mindist.contact_dot_diff_center = diff_center.dot_product(in mindist.contact_plane);
		}

		m_cache_P.get_object_cache().transform_vector_to_object_coords(in Lot2, ref Lot2);

		IVP_Compact_Edge* NKmax = null;
		IVP_DOUBLE max_s_val = P_DOUBLE_RES * qlen;

		IVP_U_Float_Point* p_os = IVP_Compact_Ledge_Solver.give_object_coords(P, m_cache_P);

		IVP_Compact_Edge* Pm = P->get_prev();
		IVP_Compact_Edge* e = Pm->get_opposite()->get_prev();

		for (; ; e = e->get_opposite()->get_prev())
		{
			IVP_U_Point e_vec_Pos = default;
			e_vec_Pos.subtract(in *IVP_Compact_Ledge_Solver.give_object_coords(e, m_cache_P), in *p_os);
			IVP_DOUBLE angle = e_vec_Pos.dot_product(in Lot2);
			if (angle > 0)
			{
				angle *= IVP_Inline_Math.isqrt_float(e_vec_Pos.quad_length());
				if (angle > max_s_val)
				{
					max_s_val = angle;
					NKmax = e;
				}
			}
			if (e == Pm) break;
		}

		while (NKmax != null)
		{
			if (max_s_val < P_RES_EPS)
			{
				IVP_KK_Input kkin = new IVP_KK_Input(K, NKmax, m_cache_K, m_cache_P);
				IVP_Unscaled_KK_Result kkr = default;
				IVP_RETURN_TYPE check = IVP_Compact_Ledge_Solver.calc_unscaled_KK_vals(kkin, ref kkr);
				if (check == IVP_FAULT || kkr.checks_L[0] < 0.0f)
				{
					break;
				}
			}
			return p_minimize_KK(NKmax, K, m_cache_P, m_cache_K);
		}

		m_cache_P.tmp.synapse.update_synapse(P, IVP_ST_POINT);
		m_cache_K.tmp.synapse.update_synapse(K, IVP_ST_EDGE);

		return IVP_MRC_OK;
	}
}
