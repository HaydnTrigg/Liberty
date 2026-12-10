
namespace Liberty.Physics;

public unsafe partial class IVP_Contact_Point
{
	private void p_calc_friction_qr_PF(in IVP_U_Point pp,
		IVP_Compact_Edge* F,
		IVP_Cache_Ledge_Point m_cache_F,
		IVP_Impact_Solver_Long_Term info,
		ref IVP_U_Float_Point diff_contact_vec)
	{
		info.contact_point_ws.set(in pp);

		IVP_U_Point pp_Fos = default;
		m_cache_F.get_object_cache().transform_position_to_object_coords(in pp, ref pp_Fos);

		if (cp_status == IVP_CPBS_NEEDS_RECHECK)
		{
			this.cp_status = IVP_CPBS_NORMAL;
			IVP_Unscaled_QR_Result qr = default;
			IVP_Compact_Ledge_Solver.calc_unscaled_qr_vals_F_space(m_cache_F.get_compact_ledge(), F, in pp_Fos, ref qr);
			if (qr.is_outside() != IVP_FALSE)
			{
				info.friction_is_broken = IVP_TRUE;
			}
		}
		{
			IVP_U_Point wHesse_vecF_Fos = default;
			IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(F, m_cache_F.get_compact_ledge(), ref wHesse_vecF_Fos);
			wHesse_vecF_Fos.mult(inv_triangle_det);

			IVP_U_Point hesse_vec_ws = default;
			m_cache_F.get_object_cache().transform_vector_to_world_coords(in wHesse_vecF_Fos, ref hesse_vec_ws);

			IVP_U_Float_Point* F_O_Fos = IVP_Compact_Ledge_Solver.give_object_coords(F, m_cache_F);
			IVP_U_Float_Point* F_1_Fos = IVP_Compact_Ledge_Solver.give_object_coords(F->get_next(), m_cache_F);
			last_gap_len = wHesse_vecF_Fos.dot_product(in pp_Fos) - wHesse_vecF_Fos.dot_product(in *F_O_Fos);
			info.surf_normal.set_multiple(in hesse_vec_ws, -1.0f);

			IVP_U_Float_Point qvec_Fos = default;
			qvec_Fos.subtract(in *F_1_Fos, in *F_O_Fos);
			m_cache_F.get_object_cache().transform_vector_to_world_coords(in qvec_Fos, ref info.span_friction_v[0]);
		}
	}

	private void p_calc_friction_s_PP(in IVP_U_Point pp0, in IVP_U_Point pp1, IVP_Impact_Solver_Long_Term info, ref IVP_U_Float_Point diff_contact_vec)
	{
		IVP_U_Point dist_vec = default;
		dist_vec.subtract(in pp1, in pp0);
		last_gap_len = dist_vec.real_length_plus_normize();
		info.surf_normal.set(in dist_vec);

		IVP_U_Float_Point magic_world_random_vec = default;

		if (info.surf_normal.k[0] * info.surf_normal.k[0] < 0.9f)
		{
			magic_world_random_vec.set(1, 0, 0);
		}
		else
		{
			magic_world_random_vec.set(0, 0, 1);
		}
		info.span_friction_v[0].inline_calc_cross_product_and_normize(in info.surf_normal, in magic_world_random_vec);
		info.contact_point_ws.set(in pp0);
	}

	private void p_calc_friction_s_PK(in IVP_U_Point pp, IVP_Compact_Edge* K,
		IVP_Cache_Ledge_Point m_cache_K, IVP_Impact_Solver_Long_Term info, ref IVP_U_Float_Point diff_contact_vec)
	{
		IVP_U_Point tp = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(K, m_cache_K, ref tp);
		IVP_U_Point tp_next = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(K->get_next(), m_cache_K, ref tp_next);

		IVP_U_Float_Point vec1 = default, vec2 = default;
		vec1.subtract(in tp_next, in tp);
		vec2.subtract(in pp, in tp);
		IVP_DOUBLE i_len = IVP_Inline_Math.isqrt_double(vec1.quad_length());

		IVP_U_Float_Point vert_12 = default;
		vert_12.inline_calc_cross_product(in vec1, in vec2);
		IVP_DOUBLE distance = vert_12.real_length() * i_len;
		last_gap_len = distance;

		if (distance * distance > P_DOUBLE_EPS)
		{
			vert_12.set_multiple(in vert_12, i_len / distance);
		}
		else
		{
			vert_12.set(1.0f, 0.0f, 0.0f);
		}
		info.surf_normal.inline_calc_cross_product_and_normize(in vec1, in vert_12);
		info.contact_point_ws.set(in pp);

		info.span_friction_v[0].set(in vert_12);

		if (cp_status == IVP_CPBS_NEEDS_RECHECK)
		{
			this.cp_status = IVP_CPBS_NORMAL;
			IVP_DOUBLE iqlen = i_len * i_len;
			IVP_DOUBLE s = vec1.dot_product(in vec2) * iqlen;
			if (s < 0.0f || s > 1.0f)
			{
				info.friction_is_broken = IVP_TRUE;
			}
		}
	}

	private void p_calc_friction_ss_KK(IVP_Compact_Edge* K, IVP_Compact_Edge* L,
		IVP_Cache_Ledge_Point m_cache_K,
		IVP_Cache_Ledge_Point m_cache_L, IVP_Impact_Solver_Long_Term info, ref IVP_U_Float_Point diff_contact_vec)
	{
		IVP_DOUBLE sl, sk;

		IVP_U_Point norm = default, Kvec = default, Lvec = default;
		IVP_U_Point Kp = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(K, m_cache_K, ref Kp);
		IVP_U_Point Kp_next = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(K->get_next(), m_cache_K, ref Kp_next);
		IVP_U_Point Lp = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(L, m_cache_L, ref Lp);
		IVP_U_Point Lp_next = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(L->get_next(), m_cache_L, ref Lp_next);

		Lvec.subtract(in Lp_next, in Lp);
		Lvec.fast_normize();
		Kvec.subtract(in Kp_next, in Kp);
		Kvec.fast_normize();

		norm.calc_cross_product(in Kvec, in Lvec);

		IVP_DOUBLE quad_dist = norm.quad_length();

		if (quad_dist > (P_DOUBLE_RES * P_DOUBLE_RES))
		{
			IVP_U_Point K_area = default;
			IVP_U_Point L_area = default;
			K_area.calc_cross_product(in Kvec, in norm);
			L_area.calc_cross_product(in Lvec, in norm);

			IVP_DOUBLE a, b, x;
			a = K_area.dot_product(in Lp);
			b = K_area.dot_product(in Lp_next);
			IVP_DOUBLE inv_a_b = 1.0f / (a - b);
			x = K_area.dot_product(in Kp);
			sl = (a - x) * inv_a_b;

			a = L_area.dot_product(in Kp);
			b = L_area.dot_product(in Kp_next);
			inv_a_b = 1.0f / (a - b);
			x = L_area.dot_product(in Lp);
			sk = (a - x) * inv_a_b;

			IVP_U_Point vec0 = default, vec1 = default;
			vec0.subtract(in Kp_next, in Kp);
			vec1.subtract(in Lp_next, in Lp);

			IVP_U_Point world_edge_space0 = default, world_edge_space1 = default;
			world_edge_space0.set_interpolate(in Kp, in Kp_next, sk);
			world_edge_space1.set_interpolate(in Lp, in Lp_next, sl);

			IVP_U_Point world_diff_vec = default;
			world_diff_vec.subtract(in world_edge_space1, in world_edge_space0);

			IVP_DOUBLE length = world_diff_vec.real_length();

			if (length > P_DOUBLE_EPS)
			{
				last_gap_len = length;
				info.surf_normal.set_multiple(in world_diff_vec, 1.0f / length);
			}
			else
			{
				last_gap_len = 0.0f;
				info.surf_normal.set_multiple(in norm, 1.0f / IVP_Inline_Math.ivp_sqrtf(quad_dist));
			}

			info.span_friction_v[0].set(in Kvec);
			info.contact_point_ws.set(in world_edge_space0);

			if (cp_status == IVP_CPBS_NEEDS_RECHECK)
			{
				this.cp_status = IVP_CPBS_NORMAL;
				if (sl < 0.0f || sl > 1.0f || sk < 0.0f || sk > 1.0f)
				{
					info.friction_is_broken = IVP_TRUE;
				}
			}
		}
		else
		{
			info.friction_is_broken = IVP_TRUE;
			diff_contact_vec.set_to_zero();
			last_gap_len = ivp_mindist_settings.keeper_dist;
			info.contact_point_ws.set(in Kp);
			info.surf_normal.set(1.0f, 0.0f, 0.0f);
			info.span_friction_v[0].set(0.0f, 1.0f, 0.0f);
			sk = 0.0f;
			sl = 0.0f;
		}
	}

	internal void reset_time(IVP_Time offset)
	{
		last_time_of_recalc_friction_s_vals -= offset;
	}

	public void recalc_friction_s_vals()
	{
		IVP_Environment env = get_synapse(0).get_object().get_environment();

		IVP_Impact_Solver_Long_Term info = new IVP_Impact_Solver_Long_Term();
		info.init_tmp_contact_info();
		this.tmp_contact_info = info;

		IVP_Synapse_Friction syn0 = this.get_synapse(0);
		IVP_Synapse_Friction syn1 = this.get_synapse(1);

		env.get_statistic_manager().processed_fmindists++;

		IVP_SYNAPSE_POLYGON_STATUS stat0 = syn0.get_status();
		IVP_SYNAPSE_POLYGON_STATUS stat1 = syn1.get_status();

		{
			IVP_U_Float_Point diff_vec_contact = default; diff_vec_contact.set_to_zero();
			IVP_Cache_Ledge_Point m_cache_0 = new IVP_Cache_Ledge_Point();
			IVP_Cache_Ledge_Point m_cache_1 = new IVP_Cache_Ledge_Point();

			IVP_Compact_Edge* e1 = syn1.edge;
			m_cache_1.init_cache_ledge_point(syn1.l_obj, e1->get_compact_ledge());
			m_cache_1.tmp.synapse_friction = syn1;

			IVP_Compact_Edge* e0 = syn0.edge;
			m_cache_0.init_cache_ledge_point(syn0.l_obj, e0->get_compact_ledge());
			m_cache_0.tmp.synapse_friction = syn0;

			IVP_U_Point point0_position_ws = default;

			switch (stat0)
			{
				case IVP_ST_BALL:
				{
					point0_position_ws.set(in m_cache_0.get_object_cache().m_world_f_object.get_position());
					this.cp_status = IVP_CPBS_NEEDS_RECHECK;
					goto ball_same_as_point;
				}

				case IVP_ST_POINT:
				{
					IVP_Compact_Ledge_Solver.give_world_coords_AT(e0, m_cache_0, ref point0_position_ws);
					goto ball_same_as_point;
				}
				case IVP_ST_EDGE:
				{
					p_calc_friction_ss_KK(e0, e1, m_cache_0, m_cache_1, info, ref diff_vec_contact);
					break;
				}
				default:
					throw ivp_fatal_error();
			}
			goto stat0_done;

		ball_same_as_point:
			switch (stat1)
			{
				case IVP_ST_BALL:
				{
					ref readonly IVP_U_Point tp2 = ref m_cache_1.get_object_cache().m_world_f_object.get_position();
					p_calc_friction_s_PP(in point0_position_ws, in tp2, info, ref diff_vec_contact);
					break;
				}

				case IVP_ST_POINT:
				{
					IVP_U_Point tp2 = default; IVP_Compact_Ledge_Solver.give_world_coords_AT(e1, m_cache_1, ref tp2);
					p_calc_friction_s_PP(in point0_position_ws, in tp2, info, ref diff_vec_contact);
					break;
				}
				case IVP_ST_EDGE:
				{
					p_calc_friction_s_PK(in point0_position_ws, e1, m_cache_1, info, ref diff_vec_contact);
					break;
				}
				case IVP_ST_TRIANGLE:
				{
					p_calc_friction_qr_PF(in point0_position_ws, e1, m_cache_1, info, ref diff_vec_contact);
					break;
				}
				default:
					throw ivp_fatal_error();
			}

		stat0_done:
			{
				IVP_FLOAT first_radius = syn0.l_obj.get_extra_radius();
				info.contact_point_ws.add_multiple(in info.surf_normal, first_radius);
				last_gap_len -= first_radius + syn1.l_obj.get_extra_radius();
			}

			if (last_gap_len < 0.0f)
			{
				last_gap_len = 0.0f;
			}
			m_cache_0.remove_reference();
			m_cache_1.remove_reference();
		}
		info.span_friction_v[0].normize();
		info.span_friction_v[1].inline_calc_cross_product(in info.surf_normal, in info.span_friction_v[0]);

		IVP_U_Float_Point delta_velocity_ws = default;
		{

			IVP_Core core0 = syn0.get_object().get_core();

			if (core0.physical_unmoveable == IVP_FALSE)
			{
				IVP_U_Float_Point surface_normal_cs = default;

				ref readonly IVP_U_Matrix m_world_f_core = ref core0.get_m_world_f_core_PSI();
				m_world_f_core.inline_vimult4(in info.contact_point_ws, ref info.contact_point_cs[0]);
				m_world_f_core.inline_vimult3(in info.surf_normal, ref surface_normal_cs);

				info.contact_cross_nomal_cs[0].inline_calc_cross_product(in info.contact_point_cs[0], in surface_normal_cs);
				core0.get_surface_speed_on_test(in info.contact_point_cs[0], in core0.speed, in core0.rot_speed, ref delta_velocity_ws);

				IVP_U_Float_Point hp = default; hp.set_pairwise_mult(in info.contact_cross_nomal_cs[0], in core0.get_inv_rot_inertia());
				info.inv_virtual_mass = info.contact_cross_nomal_cs[0].dot_product(in hp) + core0.get_inv_mass();
			}
			else
			{
				core0 = null;
				delta_velocity_ws.set_to_zero();
				info.inv_virtual_mass = 0.0f;
				info.contact_point_cs[0].set_to_zero();
				info.contact_cross_nomal_cs[0].set_to_zero();
			}
			info.contact_core[0] = core0;
		}
		{
			IVP_Core core1 = syn1.get_object().get_core();
			if (core1.physical_unmoveable == IVP_FALSE)
			{
				IVP_U_Float_Point surface_normal_cs = default;

				ref readonly IVP_U_Matrix m_world_f_core = ref core1.get_m_world_f_core_PSI();
				m_world_f_core.inline_vimult4(in info.contact_point_ws, ref info.contact_point_cs[1]);
				m_world_f_core.inline_vimult3(in info.surf_normal, ref surface_normal_cs);

				info.contact_cross_nomal_cs[1].inline_calc_cross_product(in info.contact_point_cs[1], in surface_normal_cs);

				IVP_U_Float_Point dh = default;
				core1.get_surface_speed_on_test(in info.contact_point_cs[1], in core1.speed, in core1.rot_speed, ref dh);
				delta_velocity_ws.subtract(in dh);

				IVP_U_Float_Point hp = default; hp.set_pairwise_mult(in info.contact_cross_nomal_cs[1], in core1.get_inv_rot_inertia());
				info.inv_virtual_mass += info.contact_cross_nomal_cs[1].dot_product(in hp) + core1.get_inv_mass();
			}
			else
			{
				info.contact_point_cs[1].set_to_zero();
				info.contact_cross_nomal_cs[1].set_to_zero();
				core1 = null;
			}
			info.contact_core[1] = core1;
		}
		info.virtual_mass = 1.0f / info.inv_virtual_mass;
		{
			IVP_Time ctime = syn0.get_object().environment.get_current_time();
			IVP_DOUBLE dt = ctime - this.last_time_of_recalc_friction_s_vals;
			this.last_time_of_recalc_friction_s_vals = ctime;

			this.span_friction_s[0] -= delta_velocity_ws.dot_product(in info.span_friction_v[0]) * dt;
			this.span_friction_s[1] -= delta_velocity_ws.dot_product(in info.span_friction_v[1]) * dt;
		}
	}
}

public partial class IVP_Friction_Manager
{
	public static IVP_Contact_Point get_associated_contact_point(IVP_Mindist mindist)
	{
		{
			IVP_Synapse_Friction syn0;
			IVP_Real_Object obj0 = mindist.get_synapse(0).get_object();
			IVP_Real_Object obj1 = mindist.get_synapse(1).get_object();
			for (syn0 = obj0.get_first_friction_synapse(); syn0 != null; syn0 = syn0.get_next())
			{
				IVP_Contact_Point md = syn0.get_contact_point();
				if (md.get_synapse(0).get_object() == obj1 || md.get_synapse(1).get_object() == obj1)
				{
					if (md.is_same_as(mindist) != IVP_FALSE)
					{
						return md;
					}
				}
			}
		}
		return null;
	}

	public static IVP_Contact_Point generate_contact_point(IVP_Mindist mindist, ref IVP_BOOL successful)
	{
		if (mindist.mindist_status != IVP_MD_EXACT)
		{
			successful = IVP_FALSE;
			return null;
		}

		IVP_Contact_Point already_exists_fmd = get_associated_contact_point(mindist);
		if (already_exists_fmd != null)
		{
			successful = IVP_FALSE;
			return already_exists_fmd;
		}

		IVP_Contact_Point friction = new IVP_Contact_Point(mindist);

		successful = IVP_TRUE;
		return friction;
	}
}
