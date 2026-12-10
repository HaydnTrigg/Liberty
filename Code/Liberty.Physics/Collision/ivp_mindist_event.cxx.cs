
using System;
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

internal sealed class IVP_3D_Solver_PF_COLL : IVP_3D_Solver
{
	public IVP_U_Point point_object;

	public IVP_U_Point hesse_of_area_object;
	public IVP_U_Point point_of_area_object;

	public override IVP_DOUBLE get_value(ref IVP_U_Matrix A_w_f_c, ref IVP_U_Matrix B_w_f_c)
	{
		IVP_3D_Solver_PF_COLL t = this;
		IVP_U_Point point_world = default;
		A_w_f_c.vmult4(in t.point_object, ref point_world);

		IVP_U_Point hesse_of_area_world = default, point_of_area_world = default;
		B_w_f_c.inline_vmult4(in t.point_of_area_object, ref point_of_area_world);
		B_w_f_c.inline_vmult3(in t.hesse_of_area_object, ref hesse_of_area_world);

		IVP_U_Point point_minus_area_world = default;
		point_minus_area_world.subtract(in point_world, in point_of_area_world);
		IVP_DOUBLE res = point_minus_area_world.dot_product(in hesse_of_area_world);
		return res;
	}
}

internal sealed class IVP_3D_Solver_VEC_PARALLEL_AREA : IVP_3D_Solver
{
	public IVP_U_Point vec_object;

	public IVP_U_Point hesse_of_area_object;

	public override IVP_DOUBLE get_value(ref IVP_U_Matrix A_w_f_c, ref IVP_U_Matrix B_w_f_c)
	{
		IVP_3D_Solver_VEC_PARALLEL_AREA t = this;
		IVP_U_Point vec_world = default;
		A_w_f_c.vmult3(in t.vec_object, ref vec_world);

		IVP_U_Point hesse_of_area_world = default;
		B_w_f_c.vmult3(in t.hesse_of_area_object, ref hesse_of_area_world);

		IVP_DOUBLE res = vec_world.dot_product(in hesse_of_area_world);
		return res;
	}
}

internal sealed class IVP_3D_Solver_DISTANCE_OF_TWO_POINTS : IVP_3D_Solver
{
	public IVP_U_Point A_object;
	public IVP_U_Point B_object;
	public IVP_U_Point normized_direction_world_at_t0;

	public override IVP_DOUBLE get_value(ref IVP_U_Matrix A_w_f_c, ref IVP_U_Matrix B_w_f_c)
	{
		IVP_3D_Solver_DISTANCE_OF_TWO_POINTS t = this;

		IVP_U_Point A_world = default;
		IVP_U_Point B_world = default;
		A_w_f_c.vmult4(in t.A_object, ref A_world);
		B_w_f_c.vmult4(in t.B_object, ref B_world);
		IVP_U_Point dir_world = default;
		dir_world.subtract(in B_world, in A_world);
		IVP_DOUBLE res = dir_world.quad_length();

		const IVP_DOUBLE linear_factor = 1.2f;
		IVP_DOUBLE linear_dist = dir_world.dot_product(in normized_direction_world_at_t0) * linear_factor;

		if (linear_dist * IVP_Inline_Math.fabsd(linear_dist) < res)
		{
			return linear_dist;
		}

		return IVP_Inline_Math.sqrtd(res);
	}
}

internal sealed class IVP_3D_Solver_S_VALS : IVP_3D_Solver
{
	public IVP_U_Point P_object;
	public IVP_U_Point K_object;
	public IVP_U_Point K_vec_object;

	public override IVP_DOUBLE get_value(ref IVP_U_Matrix A_w_f_c, ref IVP_U_Matrix B_w_f_c)
	{
		IVP_3D_Solver_S_VALS t = this;

		IVP_U_Point P_world = default;
		IVP_U_Point K_world = default;
		IVP_U_Point K_vec_world = default;
		A_w_f_c.vmult4(in t.P_object, ref P_world);
		B_w_f_c.vmult4(in t.K_object, ref K_world);
		B_w_f_c.vmult3(in t.K_vec_object, ref K_vec_world);

		IVP_U_Point PK = default;
		PK.subtract(in K_world, in P_world);
		IVP_DOUBLE res = PK.dot_product(in K_vec_world);
		return res;
	}
}

internal sealed class IVP_3D_Solver_PK_KK : IVP_3D_Solver
{
	public IVP_U_Point P_object;
	public IVP_U_Point P_ne_vec_object;
	public IVP_U_Point K_object;
	public IVP_U_Point K_vec_object;

	public override IVP_DOUBLE get_value(ref IVP_U_Matrix A_w_f_c, ref IVP_U_Matrix B_w_f_c)
	{
		IVP_3D_Solver_PK_KK t = this;

		IVP_U_Point P_world = default;
		IVP_U_Point P_ne_vec_world = default;
		IVP_U_Point K_world = default;
		IVP_U_Point K_vec_world = default;
		A_w_f_c.vmult4(in t.P_object, ref P_world);
		A_w_f_c.vmult3(in t.P_ne_vec_object, ref P_ne_vec_world);
		B_w_f_c.vmult4(in t.K_object, ref K_world);
		B_w_f_c.vmult3(in t.K_vec_object, ref K_vec_world);

		IVP_U_Point KP = default;
		KP.subtract(in P_world, in K_world);

		IVP_U_Point Lot = default;
		Lot.inline_calc_cross_product(in K_vec_world, in KP);
		Lot.inline_calc_cross_product_and_normize(in Lot, in K_vec_world);
		IVP_DOUBLE res = Lot.dot_product(in P_ne_vec_world);

		return res;
	}
}

internal sealed class IVP_3D_Solver_PK_COLL : IVP_3D_Solver
{
	public IVP_DOUBLE plane_offset;
	public IVP_U_Float_Point P_object;
	public IVP_U_Float_Point K_object;
	public IVP_U_Point K_vec_object;
	public IVP_U_Point K_Lot_object;

	public override IVP_DOUBLE get_value(ref IVP_U_Matrix A_w_f_c, ref IVP_U_Matrix B_w_f_c)
	{
		IVP_3D_Solver_PK_COLL t = this;

		IVP_U_Point P_world = default;
		IVP_U_Point K_world = default;
		IVP_U_Point K_vec_world = default;
		IVP_U_Point K_Lot_world = default;
		A_w_f_c.vmult4(in t.P_object, ref P_world);
		B_w_f_c.vmult4(in t.K_object, ref K_world);
		B_w_f_c.vmult3(in t.K_vec_object, ref K_vec_world);
		B_w_f_c.vmult3(in t.K_Lot_object, ref K_Lot_world);

		IVP_U_Point PK = default;
		PK.subtract(in K_world, in P_world);
		IVP_U_Point H = default;
		H.calc_cross_product(in PK, in K_vec_world);
		IVP_DOUBLE res = H.real_length();
		IVP_DOUBLE res2 = H.dot_product(in K_Lot_world) + plane_offset;
		if (res2 < res) return res2;
		return res;
	}
}

internal sealed class IVP_3D_Solver_PF_NPF : IVP_3D_Solver
{
	public IVP_U_Point vec_object;

	public IVP_U_Point hesse_of_area_object;

	public override IVP_DOUBLE get_value(ref IVP_U_Matrix A_w_f_c, ref IVP_U_Matrix B_w_f_c)
	{
		IVP_U_Point hesse_world = default;
		IVP_U_Point hesse_other_object = default;

		B_w_f_c.vmult3(in hesse_of_area_object, ref hesse_world);
		A_w_f_c.vimult3(in hesse_world, ref hesse_other_object);

		IVP_DOUBLE res = hesse_other_object.dot_product(in vec_object);
		return res;
	}
}

internal sealed class IVP_3D_Solver_KK_COLL : IVP_3D_Solver
{
	public IVP_U_Point k_point_object;
	public IVP_U_Point k_vec_object;

	public IVP_U_Point l_point_object;
	public IVP_U_Point l_vec_object;

	public IVP_DOUBLE side;

	public override IVP_DOUBLE get_value(ref IVP_U_Matrix K_w_f_c, ref IVP_U_Matrix L_w_f_c)
	{
		IVP_U_Point k_vec_world = default;
		IVP_U_Point l_vec_world = default;

		IVP_U_Point k_point_world = default;
		IVP_U_Point l_point_world = default;

		K_w_f_c.vmult3(in k_vec_object, ref k_vec_world);
		K_w_f_c.vmult4(in k_point_object, ref k_point_world);

		L_w_f_c.vmult3(in l_vec_object, ref l_vec_world);
		L_w_f_c.vmult4(in l_point_object, ref l_point_world);

		IVP_U_Point H = default;
		H.calc_cross_product(in k_vec_world, in l_vec_world);

		IVP_DOUBLE res = H.dot_product(in k_point_world) - H.dot_product(in l_point_world);
		IVP_DOUBLE iH_len = IVP_Inline_Math.isqrt_float(H.quad_length());
		res *= iH_len;
		return res * side;
	}
}

internal sealed class IVP_3D_Solver_KK_PARALLEL : IVP_3D_Solver
{
	public IVP_U_Point k_vec_object;
	public IVP_U_Point l_vec_object;

	public override IVP_DOUBLE get_value(ref IVP_U_Matrix K_w_f_c, ref IVP_U_Matrix L_w_f_c)
	{
		IVP_U_Point k_vec_world = default;
		IVP_U_Point l_vec_world = default;

		K_w_f_c.vmult3(in k_vec_object, ref k_vec_world);
		L_w_f_c.vmult3(in l_vec_object, ref l_vec_world);

		IVP_U_Point H = default;
		H.calc_cross_product(in k_vec_world, in l_vec_world);
		IVP_DOUBLE res = H.quad_length();
		return res;
	}
}

public partial class IVP_U_Matrix_Cache
{
	public IVP_U_Matrix_Cache(IVP_Cache_Object co)
	{
		p_init(co);
	}
}

public unsafe partial class IVP_Mindist_Event_Solver
{
	static IVP_Mindist_Event_Solver()
	{
		init_mim_function_table();
	}

	protected void calc_next_event_PF(IVP_Compact_Edge* P, IVP_Compact_Edge* F,
		IVP_Cache_Ledge_Point m_cache_P,
		IVP_Cache_Ledge_Point m_cache_F)
	{

		IVP_U_Matrix_Cache cache_P = new IVP_U_Matrix_Cache(m_cache_P.clp_cache_object);
		IVP_U_Matrix_Cache cache_F = new IVP_U_Matrix_Cache(m_cache_F.clp_cache_object);

		IVP_DOUBLE max_rot_speed = cache_P.core.abs_omega + cache_F.core.abs_omega;
		event_time_out = t_max;

		IVP_3D_Solver_PF_COLL pf_coll_solver = new IVP_3D_Solver_PF_COLL();

		{
			pf_coll_solver.point_object.set(in *IVP_Compact_Ledge_Solver.give_object_coords(P, m_cache_P));
			pf_coll_solver.point_of_area_object.set(in *IVP_Compact_Ledge_Solver.give_object_coords(F, m_cache_F));

			IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(F, m_cache_F.get_compact_ledge(), ref pf_coll_solver.hesse_of_area_object);
			pf_coll_solver.hesse_of_area_object.fast_normize();

			pf_coll_solver.set_max_deviation(this.max_coll_speed);

			IVP_FLOAT radius = mindist.sum_extra_radius;
			IVP_DOUBLE sec_dist1 = mindist.get_coll_dist() + radius;
			IVP_DOUBLE real_coll = ivp_mindist_settings.real_coll_dist + 0.5f * radius;
			IVP_DOUBLE now_len = mindist.len_numerator + radius;
			IVP_BOOL result = pf_coll_solver.find_first_t_for_value_coll(sec_dist1, real_coll, t_now, event_time_out,
				cache_P, cache_F, ref now_len, ref event_time_out);
			if (result != IVP_FALSE)
			{
				event_type_out = IVP_COLL_PF_COLL;
			}
		}

		IVP_3D_Solver_PF_NPF pf_npf_solver = new IVP_3D_Solver_PF_NPF();

		pf_npf_solver.hesse_of_area_object = pf_coll_solver.hesse_of_area_object;
		IVP_DOUBLE sec_dist;
		{
			IVP_DOUBLE real_dist = (mindist.get_coll_dist() < mindist.len_numerator) ? mindist.get_coll_dist() : mindist.len_numerator;
			real_dist += mindist.sum_extra_radius * 0.1f;
			sec_dist = -ivp_mindist_settings.mindist_change_force_dist * m_cache_F.get_core().inv_object_diameter;
			sec_dist *= real_dist;
			sec_dist /= mindist.get_coll_dist();
		}
		IVP_U_Point wHesseF = default;
		IVP_U_Point hesse_in_P_object = default;
		{
			m_cache_F.get_object_cache().m_world_f_object.vmult3(in pf_npf_solver.hesse_of_area_object, ref wHesseF);
			m_cache_P.get_object_cache().m_world_f_object.vimult3(in wHesseF, ref hesse_in_P_object);
		}

		pf_npf_solver.set_max_deviation(max_rot_speed + P_DOUBLE_EPS);
		IVP_DOUBLE max_grad_change = pf_npf_solver.max_deviation * (event_time_out - t_now);

		IVP_U_Float_Point* p_object = IVP_Compact_Ledge_Solver.give_object_coords(P, m_cache_P);
		for (IVP_Compact_Edge* e = P->get_prev()->get_opposite(); ; e = e->get_prev()->get_opposite())
		{
			IVP_U_Float_Point* p_next_object = IVP_Compact_Ledge_Solver.give_object_coords(e->get_next(), m_cache_P);
			IVP_U_Point vec_object = default;
			vec_object.subtract(in *p_next_object, in *p_object);
			IVP_DOUBLE grad = hesse_in_P_object.dot_product(in vec_object);
			IVP_DOUBLE qlen = vec_object.quad_length();
			IVP_DOUBLE ilen = IVP_Inline_Math.isqrt_float(qlen);
			grad *= ilen;
			if (grad < max_grad_change)
			{
				pf_npf_solver.vec_object.set_multiple(in vec_object, ilen);
				IVP_BOOL found_flag;
				found_flag = pf_npf_solver.find_first_t_for_value_max_dev(sec_dist, t_now, event_time_out, 0,
					cache_P, cache_F, ref grad, ref event_time_out);
				if (found_flag != IVP_FALSE)
				{
					event_type_out = IVP_COLL_PF_NPF;
				}
			}
			if (e == P) break;
		}
	}

	protected void calc_next_event_BF(IVP_Compact_Edge* F,
		IVP_Cache_Object m_cache_B,
		IVP_Cache_Ledge_Point m_cache_F)
	{

		IVP_U_Matrix_Cache cache_P = new IVP_U_Matrix_Cache(m_cache_B);
		IVP_U_Matrix_Cache cache_F = new IVP_U_Matrix_Cache(m_cache_F.clp_cache_object);

		IVP_3D_Solver_PF_COLL pf_coll_solver = new IVP_3D_Solver_PF_COLL();
		{
			pf_coll_solver.point_object.set_to_zero();
			pf_coll_solver.point_of_area_object.set(in *IVP_Compact_Ledge_Solver.give_object_coords(F, m_cache_F));

			IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(F, m_cache_F.get_compact_ledge(), ref pf_coll_solver.hesse_of_area_object);
			pf_coll_solver.hesse_of_area_object.fast_normize();
			pf_coll_solver.set_max_deviation(this.max_coll_speed);

			IVP_FLOAT radius = mindist.sum_extra_radius;
			IVP_DOUBLE sec_dist = mindist.get_coll_dist() + radius;
			IVP_DOUBLE real_coll = ivp_mindist_settings.real_coll_dist + 0.5f * radius;
			IVP_DOUBLE now_len = mindist.len_numerator + radius;

			IVP_BOOL result = pf_coll_solver.find_first_t_for_value_coll(sec_dist, real_coll, t_now, t_max,
				cache_P, cache_F, ref now_len, ref event_time_out);
			if (result != IVP_FALSE)
			{
				event_type_out = IVP_COLL_PF_COLL;
			}
		}
	}

	protected void calc_next_event_KK(IVP_Compact_Edge* K,
		IVP_Compact_Edge* L,
		IVP_Cache_Ledge_Point m_cache_K,
		IVP_Cache_Ledge_Point m_cache_L)
	{
		IVP_U_Matrix_Cache cache_K = new IVP_U_Matrix_Cache(m_cache_K.clp_cache_object);
		IVP_U_Matrix_Cache cache_L = new IVP_U_Matrix_Cache(m_cache_L.clp_cache_object);

		IVP_3D_Solver_KK_COLL solver_kk_coll = new IVP_3D_Solver_KK_COLL();
		IVP_DOUBLE sum_abs_omega;
		{
			IVP_Core solver_K = m_cache_K.get_core();
			IVP_Core solver_L = m_cache_L.get_core();
			sum_abs_omega = solver_K.abs_omega + solver_L.abs_omega;
		}

		event_time_out = t_max;
		int side;

		{
			IVP_U_Float_Point* k = IVP_Compact_Ledge_Solver.give_object_coords(K, m_cache_K);
			IVP_U_Float_Point* kn = IVP_Compact_Ledge_Solver.give_object_coords(K->get_next(), m_cache_K);
			IVP_U_Float_Point* l = IVP_Compact_Ledge_Solver.give_object_coords(L, m_cache_L);
			IVP_U_Float_Point* ln = IVP_Compact_Ledge_Solver.give_object_coords(L->get_next(), m_cache_L);

			solver_kk_coll.k_vec_object.subtract(in *kn, in *k);
			solver_kk_coll.k_vec_object.fast_normize();
			solver_kk_coll.l_vec_object.subtract(in *ln, in *l);
			solver_kk_coll.l_vec_object.fast_normize();

			solver_kk_coll.k_point_object.set(in *k);
			solver_kk_coll.l_point_object.set(in *l);
			solver_kk_coll.set_max_deviation(this.max_coll_speed);

			{
				IVP_U_Point k_vec_world_now = default, l_vec_world_now = default;
				m_cache_L.clp_cache_object.m_world_f_object.vmult3(in solver_kk_coll.l_vec_object, ref l_vec_world_now);
				m_cache_K.clp_cache_object.m_world_f_object.vmult3(in solver_kk_coll.k_vec_object, ref k_vec_world_now);

				IVP_U_Point H = default;
				H.calc_cross_product(in k_vec_world_now, in l_vec_world_now);
				IVP_DOUBLE val = -H.dot_product(in mindist.contact_plane);

				if (val > 0.0f)
				{
					side = 0;
					solver_kk_coll.side = -1.0f;
				}
				else
				{
					side = 1;
					solver_kk_coll.side = 1.0f;
				}
			}

			IVP_BOOL found =
				solver_kk_coll.find_first_t_for_value_coll(mindist.get_coll_dist(), ivp_mindist_settings.real_coll_dist,
					t_now, event_time_out,
					cache_K, cache_L, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
			if (found != IVP_FALSE)
			{
				event_type_out = IVP_COLL_KK_COLL;
			}
		}

		IVP_3D_Solver_KK_PARALLEL solver_kk_parallel = new IVP_3D_Solver_KK_PARALLEL();
		{
			solver_kk_parallel.k_vec_object.set(in solver_kk_coll.k_vec_object);
			solver_kk_parallel.l_vec_object.set(in solver_kk_coll.l_vec_object);
			IVP_DOUBLE dev = sum_abs_omega + sum_abs_omega;
			solver_kk_parallel.set_max_deviation(dev + P_DOUBLE_EPS);
			IVP_BOOL found =
				solver_kk_parallel.find_first_t_for_value_max_dev(P_DOUBLE_EPS,
					t_now, event_time_out, 0,
					cache_K, cache_L, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
			if (found != IVP_FALSE)
			{
				event_type_out = IVP_COLL_KK_PARALLEL;
			}
		}

		IVP_Compact_Edge** F = stackalloc IVP_Compact_Edge*[4];
		F[0] = K->get_opposite();
		F[1] = K;
		F[2] = L->get_opposite();
		F[3] = L;

		ref IVP_U_Point edge_object(int i)
		{
			if (i < 2) return ref solver_kk_coll.l_vec_object;
			return ref solver_kk_coll.k_vec_object;
		}

		Span<int> reversed = stackalloc int[4];
		reversed[0] = side;
		reversed[1] = 1 - side;
		reversed[2] = side;
		reversed[3] = 1 - side;

		IVP_Array4<IVP_U_Matrix_Cache> cache_tab = default;
		cache_tab[0] = cache_L;
		cache_tab[1] = cache_L;
		cache_tab[2] = cache_K;
		cache_tab[3] = cache_K;

		IVP_Array4<IVP_Cache_Ledge_Point> m_cache_tab = default;
		m_cache_tab[0] = m_cache_L;
		m_cache_tab[1] = m_cache_L;
		m_cache_tab[2] = m_cache_K;
		m_cache_tab[3] = m_cache_K;

		IVP_3D_Solver_VEC_PARALLEL_AREA solver_KK_PF = new IVP_3D_Solver_VEC_PARALLEL_AREA();
		solver_KK_PF.set_max_deviation(sum_abs_omega + P_DOUBLE_EPS);

		for (int i = 0; i <= 3; i++)
		{
			if (reversed[i] == 0)
			{
				solver_KK_PF.vec_object.set_multiple(in edge_object(i), -1.0f);
			}
			else
			{
				solver_KK_PF.vec_object.set(in edge_object(i));
			}
			IVP_Compact_Edge* f = F[i];
			IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(f, m_cache_tab[3 - i].get_compact_ledge(), ref solver_KK_PF.hesse_of_area_object);
			solver_KK_PF.hesse_of_area_object.fast_normize();

			IVP_U_Matrix_Cache cache_e = cache_tab[i];
			IVP_U_Matrix_Cache cache_F = cache_tab[3 - i];

			IVP_DOUBLE sec_dist = -ivp_mindist_settings.mindist_change_force_dist * cache_e.core.inv_object_diameter;
			IVP_BOOL found = solver_KK_PF.find_first_t_for_value_max_dev(sec_dist,
				t_now, event_time_out, 0,
				cache_e, cache_F, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
			if (found != IVP_FALSE)
			{
				event_type_out = IVP_COLL_KK_PF;
			}
		}
	}

	protected void calc_next_event_PP(IVP_Compact_Edge* P,
		IVP_Compact_Edge* P2,
		IVP_Cache_Ledge_Point m_cache_P,
		IVP_Cache_Ledge_Point m_cache_P2)
	{
		IVP_U_Matrix_Cache cache_P = new IVP_U_Matrix_Cache(m_cache_P.clp_cache_object);
		IVP_U_Matrix_Cache cache_P2 = new IVP_U_Matrix_Cache(m_cache_P2.clp_cache_object);

		IVP_DOUBLE sum_abs_omega;
		IVP_Core solver_P = m_cache_P.get_core();
		IVP_Core solver_P2 = m_cache_P2.get_core();
		sum_abs_omega = solver_P.abs_omega + solver_P2.abs_omega;

		event_time_out = t_max;
		IVP_U_Float_Point** points_object = stackalloc IVP_U_Float_Point*[2];
		IVP_U_Float_Point* p_object = IVP_Compact_Ledge_Solver.give_object_coords(P, m_cache_P);
		IVP_U_Float_Point* p2_object = IVP_Compact_Ledge_Solver.give_object_coords(P2, m_cache_P2);
		points_object[0] = p_object;
		points_object[1] = p2_object;
		{
			IVP_3D_Solver_DISTANCE_OF_TWO_POINTS solver_pp_coll = new IVP_3D_Solver_DISTANCE_OF_TWO_POINTS();
			solver_pp_coll.A_object.set(in *p_object);
			solver_pp_coll.B_object.set(in *p2_object);

			solver_pp_coll.normized_direction_world_at_t0.set_multiple(in mindist.contact_plane, -1);
			solver_pp_coll.set_max_deviation(this.max_coll_speed);
			IVP_FLOAT radius = mindist.sum_extra_radius;
			IVP_BOOL found =
				solver_pp_coll.find_first_t_for_value_coll(mindist.get_coll_dist() + radius,
					ivp_mindist_settings.real_coll_dist + radius * 0.5f,
					t_now, t_max,
					cache_P, cache_P2, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
			if (found != IVP_FALSE)
			{
				event_type_out = IVP_COLL_PP_COLL;
			}
		}
		{
			Span<IVP_DOUBLE> deviation = stackalloc IVP_DOUBLE[2];
			IVP_DOUBLE neg_maximal_safe_s_value;
			{
				IVP_DOUBLE max_dist_PP = mindist.get_length();
				max_dist_PP += this.worst_case_speed * (event_time_out - t_now);

				IVP_DOUBLE speed_P = p_object->fast_real_length() * solver_P.abs_omega + solver_P.current_speed;
				IVP_DOUBLE speed_P2 = p2_object->fast_real_length() * solver_P2.abs_omega + solver_P2.current_speed;
				deviation[0] = speed_P + speed_P2 + max_dist_PP * solver_P2.abs_omega;
				deviation[1] = speed_P + speed_P2 + max_dist_PP * solver_P.abs_omega;

				IVP_DOUBLE object_radius = (m_cache_P.get_core().upper_limit_radius > m_cache_P2.get_core().upper_limit_radius) ? m_cache_P.get_core().upper_limit_radius : m_cache_P2.get_core().upper_limit_radius;
				IVP_DOUBLE quad_coll_dist = mindist.get_coll_dist();
				quad_coll_dist *= quad_coll_dist;
				neg_maximal_safe_s_value = -((max_dist_PP * max_dist_PP < quad_coll_dist) ? max_dist_PP * max_dist_PP : quad_coll_dist) * 0.5f / object_radius;
			}

			IVP_Array2<IVP_U_Matrix_Cache> cache = default;
			cache[0] = cache_P;
			cache[1] = cache_P2;

			IVP_Array2<IVP_Cache_Ledge_Point> mcache = default;
			mcache[0] = m_cache_P;
			mcache[1] = m_cache_P2;

			IVP_Compact_Edge** Point = stackalloc IVP_Compact_Edge*[2];
			Point[0] = P;
			Point[1] = P2;

			for (int j = 0; j < 2; j++)
			{
				IVP_Compact_Edge* point2 = Point[1 - j];

				IVP_U_Float_Point* p0 = points_object[j];
				IVP_U_Float_Point* p1 = points_object[1 - j];

				IVP_3D_Solver_S_VALS solver_pp_pk = new IVP_3D_Solver_S_VALS();
				solver_pp_pk.P_object.set(in *p0);
				solver_pp_pk.K_object.set(in *p1);
				solver_pp_pk.set_max_deviation(deviation[j]);

				for (IVP_Compact_Edge* e = point2->get_prev()->get_opposite(); ; e = e->get_prev()->get_opposite())
				{
					IVP_U_Float_Point* epn = IVP_Compact_Ledge_Solver.give_object_coords(e->get_next(), mcache[1 - j]);

					solver_pp_pk.K_vec_object.subtract(in *epn, in *p1);
					IVP_DOUBLE qlen = solver_pp_pk.K_vec_object.quad_length();
					IVP_DOUBLE inv_len = IVP_Inline_Math.isqrt_float(qlen);
					solver_pp_pk.K_vec_object.mult(inv_len);

					IVP_DOUBLE sec_dist = neg_maximal_safe_s_value * qlen * inv_len;

					if (solver_pp_pk.find_first_t_for_value_max_dev(sec_dist, t_now, event_time_out, 0,
						cache[j], cache[1 - j], ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out) != IVP_FALSE)
					{
						event_type_out = IVP_COLL_PP_PK;
					}
					if (e == point2) break;
				}
			}
		}
	}

	protected void calc_next_event_BP(IVP_Ball ball, IVP_Compact_Edge* P2,
		IVP_Cache_Object m_cache_B,
		IVP_Cache_Ledge_Point m_cache_P2)
	{
		IVP_U_Matrix_Cache cache_P = new IVP_U_Matrix_Cache(m_cache_B);
		IVP_U_Matrix_Cache cache_P2 = new IVP_U_Matrix_Cache(m_cache_P2.clp_cache_object);

		IVP_DOUBLE sum_abs_omega;
		IVP_Core solver_P = ball.get_core();
		IVP_Core solver_P2 = m_cache_P2.get_core();
		sum_abs_omega = solver_P.abs_omega + solver_P2.abs_omega;

		event_time_out = t_max;

		IVP_U_Point p_object = default; p_object.set_to_zero();
		IVP_U_Float_Point* p2_object = IVP_Compact_Ledge_Solver.give_object_coords(P2, m_cache_P2);

		{
			IVP_3D_Solver_DISTANCE_OF_TWO_POINTS solver_pp_coll = new IVP_3D_Solver_DISTANCE_OF_TWO_POINTS();
			solver_pp_coll.A_object.set(in p_object);
			solver_pp_coll.B_object.set(in *p2_object);

			solver_pp_coll.normized_direction_world_at_t0.set_multiple(in mindist.contact_plane, -1);

			solver_pp_coll.set_max_deviation(this.max_coll_speed);
			IVP_FLOAT radius = mindist.sum_extra_radius;
			IVP_BOOL found =
				solver_pp_coll.find_first_t_for_value_coll(mindist.get_coll_dist() + radius,
					ivp_mindist_settings.real_coll_dist + radius * 0.5f,
					t_now, t_max,
					cache_P, cache_P2, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
			if (found != IVP_FALSE)
			{
				event_type_out = IVP_COLL_PP_COLL;
			}
		}

		{
			IVP_DOUBLE deviation;
			IVP_DOUBLE neg_maximal_safe_s_value;
			{
				IVP_DOUBLE max_dist_PP = mindist.get_length();
				max_dist_PP += this.worst_case_speed * (event_time_out - t_now);

				IVP_DOUBLE speed_P = solver_P.current_speed;
				IVP_DOUBLE speed_P2 = p2_object->fast_real_length() * solver_P2.abs_omega + solver_P2.current_speed;
				deviation = speed_P + speed_P2 + max_dist_PP * solver_P2.abs_omega;

				IVP_DOUBLE inv_object_diameter = m_cache_P2.get_core().inv_object_diameter;
				IVP_DOUBLE quad_coll_dist = mindist.get_coll_dist();
				quad_coll_dist *= quad_coll_dist;
				neg_maximal_safe_s_value = -((max_dist_PP * max_dist_PP < quad_coll_dist) ? max_dist_PP * max_dist_PP : quad_coll_dist) * inv_object_diameter;
			}

			{
				IVP_3D_Solver_S_VALS solver_pp_pk = new IVP_3D_Solver_S_VALS();
				solver_pp_pk.P_object.set(in p_object);
				solver_pp_pk.K_object.set(in *p2_object);
				solver_pp_pk.set_max_deviation(deviation);

				for (IVP_Compact_Edge* e = P2->get_prev()->get_opposite(); ; e = e->get_prev()->get_opposite())
				{
					IVP_U_Float_Point* epn = IVP_Compact_Ledge_Solver.give_object_coords(e->get_next(), m_cache_P2);

					solver_pp_pk.K_vec_object.subtract(in *epn, in *p2_object);
					IVP_DOUBLE qlen = solver_pp_pk.K_vec_object.quad_length();
					IVP_DOUBLE inv_len = IVP_Inline_Math.isqrt_float(qlen);
					solver_pp_pk.K_vec_object.mult(inv_len);
					IVP_DOUBLE sec_dist = neg_maximal_safe_s_value * qlen * inv_len;

					if (solver_pp_pk.find_first_t_for_value_max_dev(sec_dist, t_now, event_time_out, 0,
						cache_P, cache_P2, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out) != IVP_FALSE)
					{
						event_type_out = IVP_COLL_PP_PK;
					}
					if (e == P2) break;
				}
			}
		}
	}

	protected void calc_next_event_BB(IVP_Cache_Object m_cache_A,
		IVP_Cache_Object m_cache_B)
	{
		IVP_U_Matrix_Cache cache_A = new IVP_U_Matrix_Cache(m_cache_A);
		IVP_U_Matrix_Cache cache_B = new IVP_U_Matrix_Cache(m_cache_B);

		event_time_out = t_max;

		ref readonly IVP_U_Point A_world = ref m_cache_A.m_world_f_object.get_position();
		ref readonly IVP_U_Point B_world = ref m_cache_B.m_world_f_object.get_position();

		{
			IVP_3D_Solver_DISTANCE_OF_TWO_POINTS solver_pp_coll = new IVP_3D_Solver_DISTANCE_OF_TWO_POINTS();
			solver_pp_coll.A_object.set_to_zero();
			solver_pp_coll.B_object.set_to_zero();
			solver_pp_coll.normized_direction_world_at_t0.subtract(in B_world, in A_world);
			solver_pp_coll.normized_direction_world_at_t0.normize();

			solver_pp_coll.set_max_deviation(this.max_coll_speed);
			IVP_FLOAT radius = mindist.sum_extra_radius;
			IVP_BOOL found =
				solver_pp_coll.find_first_t_for_value_coll(mindist.get_coll_dist() + radius,
					ivp_mindist_settings.real_coll_dist + radius * 0.5f,
					t_now, t_max,
					cache_A, cache_B, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
			if (found != IVP_FALSE)
			{
				event_type_out = IVP_COLL_PP_COLL;
			}
		}
	}

	protected void calc_next_event_PK(IVP_Compact_Edge* P,
		IVP_Compact_Edge* K,
		IVP_Cache_Ledge_Point m_cache_P,
		IVP_Cache_Ledge_Point m_cache_K)
	{
		IVP_U_Matrix_Cache cache_P = new IVP_U_Matrix_Cache(m_cache_P.clp_cache_object);
		IVP_U_Matrix_Cache cache_K = new IVP_U_Matrix_Cache(m_cache_K.clp_cache_object);

		IVP_DOUBLE sum_abs_omega;
		IVP_Core solver_P = m_cache_P.get_core();
		IVP_Core solver_K = m_cache_K.get_core();
		sum_abs_omega = solver_P.abs_omega + solver_K.abs_omega;

		event_time_out = t_max;

		IVP_U_Float_Point* p_object = IVP_Compact_Ledge_Solver.give_object_coords(P, m_cache_P);

		{
			IVP_3D_Solver_PK_COLL solver_pk_coll = new IVP_3D_Solver_PK_COLL();
			IVP_U_Float_Point* k_object = IVP_Compact_Ledge_Solver.give_object_coords(K, m_cache_K);
			IVP_U_Float_Point* kn_object = IVP_Compact_Ledge_Solver.give_object_coords(K->get_next(), m_cache_K);

			solver_pk_coll.P_object.set(in *p_object);
			solver_pk_coll.K_object.set(in *k_object);
			solver_pk_coll.K_vec_object.subtract(in *kn_object, in *k_object);
			solver_pk_coll.K_vec_object.fast_normize();
			solver_pk_coll.set_max_deviation(this.max_coll_speed);
			IVP_FLOAT radius = mindist.sum_extra_radius;
			solver_pk_coll.plane_offset = 0.5f * (mindist.get_coll_dist() + radius);

			{
				IVP_U_Point P_world = default;
				IVP_U_Point K_world = default;
				IVP_U_Point K_vec_world = default;
				m_cache_P.get_object_cache().transform_position_to_world_coords(in solver_pk_coll.P_object, ref P_world);
				m_cache_K.get_object_cache().transform_position_to_world_coords(in solver_pk_coll.K_object, ref K_world);
				m_cache_K.get_object_cache().transform_vector_to_world_coords(in solver_pk_coll.K_vec_object, ref K_vec_world);

				IVP_U_Point PK = default;
				PK.subtract(in K_world, in P_world);
				IVP_U_Point H = default;
				H.calc_cross_product(in PK, in K_vec_world);

				m_cache_K.get_object_cache().transform_vector_to_object_coords(in H, ref solver_pk_coll.K_Lot_object);
				solver_pk_coll.K_Lot_object.normize();
			}

			IVP_BOOL found =
				solver_pk_coll.find_first_t_for_value_coll(mindist.get_coll_dist() + radius,
					ivp_mindist_settings.real_coll_dist + radius * 0.9f,
					t_now, t_max,
					cache_P, cache_K, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
			if (found != IVP_FALSE)
			{
				event_type_out = IVP_COLL_PK_COLL;
			}
		}

		{
			IVP_3D_Solver_PF_COLL solver_pk_pf = new IVP_3D_Solver_PF_COLL();
			solver_pk_pf.set_max_deviation(this.worst_case_speed);

			solver_pk_pf.point_object.set(in *p_object);

			IVP_Compact_Edge** FF = stackalloc IVP_Compact_Edge*[2];
			FF[0] = K;
			FF[1] = K->get_opposite();

			int i;
			for (i = 0; i <= 1; i++)
			{
				IVP_Compact_Edge* F = FF[i];
				IVP_U_Point v0 = default;
				IVP_U_Float_Point* f_object = IVP_Compact_Ledge_Solver.give_object_coords(F, m_cache_K);
				IVP_U_Float_Point* fn_object = IVP_Compact_Ledge_Solver.give_object_coords(F->get_next(), m_cache_K);
				IVP_U_Float_Point* fp_object = IVP_Compact_Ledge_Solver.give_object_coords(F->get_prev(), m_cache_K);
				v0.subtract(in *fn_object, in *f_object);
				IVP_U_Point fhesse_vec = default;
				fhesse_vec.inline_set_vert_to_area_defined_by_three_points(in *f_object, in *fp_object, in *fn_object);
				solver_pk_pf.hesse_of_area_object.calc_cross_product(in v0, in fhesse_vec);
				solver_pk_pf.hesse_of_area_object.normize();

				solver_pk_pf.point_of_area_object.set(in *f_object);

				IVP_DOUBLE sec_dist = -ivp_mindist_settings.mindist_change_force_dist;
				IVP_BOOL found_flag =
					solver_pk_pf.find_first_t_for_value_max_dev(sec_dist, t_now, event_time_out, 0,
						cache_P, cache_K, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
				if (found_flag != IVP_FALSE)
				{
					event_type_out = IVP_COLL_PK_PF;
				}
			}
		}

		IVP_DOUBLE dist_PK_now = mindist.get_length();
		IVP_DOUBLE max_dev;
		{

			IVP_DOUBLE mindist_PK = dist_PK_now - this.worst_case_speed * (event_time_out - t_now);
			if (mindist_PK < P_RES_EPS) mindist_PK = P_RES_EPS;

			IVP_U_Float_Point* spp = p_object;
			IVP_DOUBLE speed_P = spp->fast_real_length() * solver_P.abs_omega + m_cache_P.get_core().current_speed;
			IVP_DOUBLE speed_K = m_cache_K.get_core().max_surface_rot_speed * solver_K.abs_omega + m_cache_K.get_core().current_speed;
			max_dev = (speed_P + speed_K) / mindist_PK + sum_abs_omega;
		}

		{
			IVP_3D_Solver_PK_KK solver_pk_kk = new IVP_3D_Solver_PK_KK();
			IVP_U_Float_Point* k_object = IVP_Compact_Ledge_Solver.give_object_coords(K, m_cache_K);
			IVP_U_Float_Point* kn_object = IVP_Compact_Ledge_Solver.give_object_coords(K->get_next(), m_cache_K);

			solver_pk_kk.P_object.set(in *p_object);
			solver_pk_kk.K_object.set(in *k_object);
			solver_pk_kk.K_vec_object.subtract(in *kn_object, in *k_object);
			solver_pk_kk.K_vec_object.fast_normize();
			solver_pk_kk.set_max_deviation(max_dev);
			IVP_DOUBLE dist;
			IVP_DOUBLE coll_dist = mindist.get_coll_dist();
			if (dist_PK_now < coll_dist)
			{
				dist = dist_PK_now;
			}
			else
			{
				dist = coll_dist;
			}
			IVP_DOUBLE sec_dist = -0.3f * dist * (m_cache_K.get_core().inv_object_diameter * 2.0f);

			for (IVP_Compact_Edge* e = P->get_prev()->get_opposite(); ; e = e->get_prev()->get_opposite())
			{
				IVP_U_Float_Point* en_object = IVP_Compact_Ledge_Solver.give_object_coords(e->get_next(), m_cache_P);

				solver_pk_kk.P_ne_vec_object.subtract(in *en_object, in *p_object);
				solver_pk_kk.P_ne_vec_object.fast_normize();

				IVP_BOOL found_flag =
					solver_pk_kk.find_first_t_for_value_max_dev(sec_dist, t_now, event_time_out, 0,
						cache_P, cache_K, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
				if (found_flag != IVP_FALSE)
				{
					event_type_out = IVP_COLL_PK_KK;
				}
				if (e == P) break;
			}
		}
	}

	protected void calc_next_event_BK(IVP_Ball ball, IVP_Compact_Edge* K,
		IVP_Cache_Object m_cache_B,
		IVP_Cache_Ledge_Point m_cache_K)
	{
		IVP_U_Matrix_Cache cache_P = new IVP_U_Matrix_Cache(m_cache_B);
		IVP_U_Matrix_Cache cache_K = new IVP_U_Matrix_Cache(m_cache_K.clp_cache_object);

		IVP_DOUBLE sum_abs_omega;
		IVP_Core solver_P = ball.get_core();
		IVP_Core solver_K = m_cache_K.get_core();
		sum_abs_omega = solver_P.abs_omega + solver_K.abs_omega;

		event_time_out = t_max;

		IVP_U_Point p_object = default; p_object.set_to_zero();

		{
			IVP_3D_Solver_PK_COLL solver_pk_coll = new IVP_3D_Solver_PK_COLL();
			IVP_U_Float_Point* k_object = IVP_Compact_Ledge_Solver.give_object_coords(K, m_cache_K);
			IVP_U_Float_Point* kn_object = IVP_Compact_Ledge_Solver.give_object_coords(K->get_next(), m_cache_K);

			solver_pk_coll.P_object.set(in p_object);
			solver_pk_coll.K_object.set(in *k_object);
			solver_pk_coll.K_vec_object.subtract(in *kn_object, in *k_object);
			solver_pk_coll.K_vec_object.fast_normize();
			solver_pk_coll.set_max_deviation(this.max_coll_speed);
			IVP_FLOAT radius = mindist.sum_extra_radius;
			solver_pk_coll.plane_offset = 0.5f * (mindist.get_coll_dist() + radius);

			{
				IVP_U_Point K_world = default;
				IVP_U_Point K_vec_world = default;
				ref readonly IVP_U_Point P_world = ref m_cache_B.m_world_f_object.get_position();

				m_cache_K.get_object_cache().transform_position_to_world_coords(in solver_pk_coll.K_object, ref K_world);
				m_cache_K.get_object_cache().transform_vector_to_world_coords(in solver_pk_coll.K_vec_object, ref K_vec_world);

				IVP_U_Point PK = default;
				PK.subtract(in K_world, in P_world);
				IVP_U_Point H = default;
				H.calc_cross_product(in PK, in K_vec_world);

				m_cache_K.get_object_cache().transform_vector_to_object_coords(in H, ref solver_pk_coll.K_Lot_object);
				solver_pk_coll.K_Lot_object.normize();
			}

			IVP_BOOL found =
				solver_pk_coll.find_first_t_for_value_coll(mindist.get_coll_dist() + radius,
					ivp_mindist_settings.real_coll_dist + radius * 0.9f,
					t_now, t_max,
					cache_P, cache_K, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
			if (found != IVP_FALSE)
			{
				event_type_out = IVP_COLL_PK_COLL;
			}
		}

		{
			IVP_3D_Solver_PF_COLL solver_pk_pf = new IVP_3D_Solver_PF_COLL();
			solver_pk_pf.set_max_deviation(this.worst_case_speed);

			solver_pk_pf.point_object.set(in p_object);

			IVP_Compact_Edge** FF = stackalloc IVP_Compact_Edge*[2];
			FF[0] = K;
			FF[1] = K->get_opposite();

			int i;
			for (i = 0; i <= 1; i++)
			{
				IVP_Compact_Edge* F = FF[i];
				IVP_U_Point v0 = default;
				IVP_U_Float_Point* f_object = IVP_Compact_Ledge_Solver.give_object_coords(F, m_cache_K);
				IVP_U_Float_Point* fn_object = IVP_Compact_Ledge_Solver.give_object_coords(F->get_next(), m_cache_K);
				IVP_U_Float_Point* fp_object = IVP_Compact_Ledge_Solver.give_object_coords(F->get_prev(), m_cache_K);
				v0.subtract(in *fn_object, in *f_object);
				IVP_U_Point fhesse_vec = default;
				fhesse_vec.inline_set_vert_to_area_defined_by_three_points(in *f_object, in *fp_object, in *fn_object);
				solver_pk_pf.hesse_of_area_object.calc_cross_product(in v0, in fhesse_vec);
				solver_pk_pf.hesse_of_area_object.normize();

				solver_pk_pf.point_of_area_object.set(in *f_object);

				IVP_DOUBLE sec_dist = -ivp_mindist_settings.mindist_change_force_dist;
				IVP_BOOL found_flag =
					solver_pk_pf.find_first_t_for_value_max_dev(sec_dist, t_now, event_time_out, 0,
						cache_P, cache_K, ref Unsafe.NullRef<IVP_DOUBLE>(), ref event_time_out);
				if (found_flag != IVP_FALSE)
				{
					event_type_out = IVP_COLL_PK_PF;
				}
			}
		}
	}

	protected static void next_event_B_POLY(IVP_Mindist_Event_Solver mim)
	{
		IVP_Synapse_Real syn0;
		IVP_Synapse_Real syn1;
		syn0 = mim.mindist.get_synapse(0);
		syn1 = mim.mindist.get_synapse(1);

		IVP_Compact_Edge* e1 = syn1.edge;
		IVP_Ball ball = syn0.get_object().to_ball();
		IVP_Cache_Object m_cache_0 = ball.get_cache_object();
		IVP_Cache_Ledge_Point m_cache_1 = new IVP_Cache_Ledge_Point(syn1.get_object().to_poly(), e1->get_compact_ledge());

		mim.event_type_out = IVP_COLL_NONE;

		switch (syn1.get_status())
		{
			case IVP_ST_POINT:
				mim.calc_next_event_BP(ball, e1, m_cache_0, m_cache_1);
				break;
			case IVP_ST_EDGE:
				mim.calc_next_event_BK(ball, e1, m_cache_0, m_cache_1);
				break;
			case IVP_ST_TRIANGLE:
				mim.calc_next_event_BF(e1, m_cache_0, m_cache_1);
				break;
			default:
				throw ivp_fatal_error();
		}

		m_cache_0.remove_reference();
		m_cache_1.remove_reference();
	}

	protected static void next_event_BB(IVP_Mindist_Event_Solver mim)
	{
		IVP_Synapse_Real syn0;
		IVP_Synapse_Real syn1;
		syn0 = mim.mindist.get_synapse(0);
		syn1 = mim.mindist.get_synapse(1);

		IVP_Ball ball0 = syn0.get_object().to_ball();
		IVP_Ball ball1 = syn1.get_object().to_ball();
		IVP_Cache_Object m_cache_0 = ball0.get_cache_object();
		IVP_Cache_Object m_cache_1 = ball1.get_cache_object();

		mim.event_type_out = IVP_COLL_NONE;

		mim.calc_next_event_BB(m_cache_0, m_cache_1);

		m_cache_0.remove_reference();
		m_cache_1.remove_reference();
	}

	protected static void next_event_default_poly_poly(IVP_Mindist_Event_Solver mim)
	{
		IVP_Synapse_Real syn0, syn1;
		syn0 = mim.mindist.get_sorted_synapse(0);
		syn1 = mim.mindist.get_sorted_synapse(1);

		IVP_Compact_Edge* e0 = syn0.edge;
		IVP_Compact_Edge* e1 = syn1.edge;

		IVP_Cache_Ledge_Point m_cache_0 = new IVP_Cache_Ledge_Point(syn0.get_object().to_poly(), e0->get_compact_ledge());
		IVP_Cache_Ledge_Point m_cache_1 = new IVP_Cache_Ledge_Point(syn1.get_object().to_poly(), e1->get_compact_ledge());

		mim.event_type_out = IVP_COLL_NONE;

		switch (syn0.get_status())
		{
			case IVP_ST_POINT:
				{
					switch (syn1.get_status())
					{
						case IVP_ST_POINT:
							{
								mim.calc_next_event_PP(e0, e1, m_cache_0, m_cache_1);
								break;
							}
						case IVP_ST_EDGE:
							{
								mim.calc_next_event_PK(e0, e1, m_cache_0, m_cache_1);
								break;
							}
						case IVP_ST_TRIANGLE:
							{
								mim.calc_next_event_PF(e0, e1, m_cache_0, m_cache_1);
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
								mim.calc_next_event_KK(e0, e1, m_cache_0, m_cache_1);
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

		m_cache_0.remove_reference();
		m_cache_1.remove_reference();
	}

	protected static void next_event_illegal(IVP_Mindist_Event_Solver mim)
	{
		throw ivp_fatal_error();
	}

	public static void init_mim_function_table()
	{
		for (int i = 0; i < (int)IVP_ST_MAX_LEGAL; i++)
		{
			for (int j = 0; j < (int)IVP_ST_MAX_LEGAL; j++)
			{
				mim_function_table[i, j] = next_event_illegal;
			}
		}
		mim_function_table[(int)IVP_ST_POINT, (int)IVP_ST_POINT] = next_event_default_poly_poly;
		mim_function_table[(int)IVP_ST_POINT, (int)IVP_ST_EDGE] = next_event_default_poly_poly;
		mim_function_table[(int)IVP_ST_POINT, (int)IVP_ST_TRIANGLE] = next_event_default_poly_poly;
		mim_function_table[(int)IVP_ST_POINT, (int)IVP_ST_BALL] = next_event_illegal;

		mim_function_table[(int)IVP_ST_EDGE, (int)IVP_ST_POINT] = next_event_illegal;
		mim_function_table[(int)IVP_ST_EDGE, (int)IVP_ST_EDGE] = next_event_default_poly_poly;
		mim_function_table[(int)IVP_ST_EDGE, (int)IVP_ST_TRIANGLE] = next_event_illegal;
		mim_function_table[(int)IVP_ST_EDGE, (int)IVP_ST_BALL] = next_event_illegal;

		mim_function_table[(int)IVP_ST_TRIANGLE, (int)IVP_ST_POINT] = next_event_illegal;
		mim_function_table[(int)IVP_ST_TRIANGLE, (int)IVP_ST_EDGE] = next_event_illegal;
		mim_function_table[(int)IVP_ST_TRIANGLE, (int)IVP_ST_TRIANGLE] = next_event_illegal;
		mim_function_table[(int)IVP_ST_TRIANGLE, (int)IVP_ST_BALL] = next_event_illegal;

		mim_function_table[(int)IVP_ST_BALL, (int)IVP_ST_POINT] = next_event_B_POLY;
		mim_function_table[(int)IVP_ST_BALL, (int)IVP_ST_EDGE] = next_event_B_POLY;
		mim_function_table[(int)IVP_ST_BALL, (int)IVP_ST_TRIANGLE] = next_event_B_POLY;
		mim_function_table[(int)IVP_ST_BALL, (int)IVP_ST_BALL] = next_event_BB;
	}
}
