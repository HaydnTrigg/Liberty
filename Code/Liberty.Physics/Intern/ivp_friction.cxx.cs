
using System;
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public unsafe partial class IVP_Synapse_Friction
{
	public void remove_friction_synapse_from_object()
	{
		if (next != null) next.prev = prev;
		if (prev != null)
		{
			prev.next = next;
		}
		else
		{
			l_obj.friction_synapses = get_next();
		}
	}

	public void init_synapse_friction(IVP_Contact_Point friction,
		IVP_Real_Object @object,
		IVP_Compact_Edge* edge_in,
		IVP_SYNAPSE_POLYGON_STATUS status_in)
	{
		l_obj = @object;
		set_contact_point(friction);
		next = @object.friction_synapses;
		prev = null;
		if (next != null) next.prev = this;
		@object.friction_synapses = this;

		status = (short)status_in;
		edge = edge_in;
	}

	public int get_material_index()
	{
		return this.edge->get_triangle()->get_material_index();
	}

	public IVP_BOOL is_same_as(IVP_Synapse_Real syn1)
	{
		IVP_Synapse_Friction syn0 = this;

		IVP_SYNAPSE_POLYGON_STATUS syn_stat = syn0.get_status();
		if (syn_stat != syn1.get_status()) return IVP_FALSE;

		switch (syn_stat)
		{
			case IVP_ST_POINT:
			{
				IVP_Compact_Ledge* l0 = syn0.edge->get_compact_ledge();
				IVP_Compact_Ledge* l1 = syn1.edge->get_compact_ledge();
				if (l0 != l1) return IVP_FALSE;

				if (syn0.edge->get_start_point_index() != syn1.edge->get_start_point_index())
				{
					return IVP_FALSE;
				}
				return IVP_TRUE;
			}
			case IVP_ST_TRIANGLE:
			{
				if (syn0.edge->get_triangle() == syn1.edge->get_triangle())
				{
					return IVP_TRUE;
				}
				else
				{
					return IVP_FALSE;
				}
			}
			case IVP_ST_BALL:
				return IVP_TRUE;
			case IVP_ST_EDGE:
			{
				if (syn0.edge == syn1.edge || syn0.edge->get_opposite() == syn1.edge)
				{
					return IVP_TRUE;
				}
				else
				{
					return IVP_FALSE;
				}
			}
			default:
				throw ivp_fatal_error();
		}
	}
}

public unsafe partial class IVP_Contact_Point
{
	public IVP_Contact_Point(IVP_Mindist md)
	{
		IVP_Synapse_Real syn0 = md.get_sorted_synapse(0);
		synapse[0].init_synapse_friction(this, syn0.get_object(), syn0.edge, syn0.get_status());
		IVP_Synapse_Real syn1 = md.get_sorted_synapse(1);
		synapse[1].init_synapse_friction(this, syn1.get_object(), syn1.edge, syn1.get_status());

		IVP_Environment env = md.get_environment();
		this.last_time_of_recalc_friction_s_vals = env.get_current_time();

		if (syn1.get_status() == IVP_ST_TRIANGLE)
		{
			IVP_Compact_Edge* e1 = syn1.edge;
			IVP_U_Point wHesse_vecF_Fos = default;
			IVP_Compact_Ledge_Solver.calc_hesse_vec_object_not_normized(e1, e1->get_compact_ledge(), ref wHesse_vecF_Fos);
			inv_triangle_det = 1.0f / wHesse_vecF_Fos.real_length();
		}

		this.old_energy_dynamic_fr = 0.0f;
		this.now_friction_pressure = 0.0f;
		this.integrated_destroyed_energy = 0.0f;
		this.cp_status = IVP_CPBS_NEEDS_RECHECK;

		this.span_friction_s[0] = 0.0f;
		this.span_friction_s[1] = 0.0f;

		this.last_gap_len = ivp_mindist_settings.friction_dist;
		has_negative_pull_since = 0;
		slowly_turn_on_keeper = IVP_SLOWLY_TURN_ON_KEEPER;
		l_friction_system = null;
		two_friction_values = IVP_FALSE;
	}

	private IVP_FLOAT two_values_friction(ref IVP_U_Float_Point real_world_friction_vec)
	{
		IVP_Material[] mtl = new IVP_Material[2];
		get_material_info(mtl);
		IVP_Impact_Solver_Long_Term info = tmp_contact_info;

		int i;
		for (i = 0; i < 2; i++)
		{
			if (mtl[i].second_friction_x_enabled != IVP_FALSE)
			{
				IVP_U_Float_Point x_direction = default;
				IVP_Core core = get_synapse(i).l_obj.friction_core;
				ref IVP_U_Matrix mat = ref core.m_world_f_core_last_psi;
				mat.get_col(IVP_INDEX_X, ref x_direction);
				ref IVP_U_Float_Point surf_normal = ref info.surf_normal;

				IVP_U_Float_Point x_in_surface = default;
				x_in_surface.set_orthogonal_part(in x_direction, in surf_normal);

				IVP_DOUBLE relevance_factor = x_in_surface.real_length();
				IVP_DOUBLE second_friction_val = mtl[i].get_second_friction_factor();
				IVP_DOUBLE other_factor = mtl[1 - i].get_friction_factor();
				IVP_DOUBLE using_friction = other_factor * second_friction_val;
				IVP_DOUBLE difference_in_friction = real_friction_factor - using_friction;
				IVP_DOUBLE effective_friction = real_friction_factor - difference_in_friction * relevance_factor;

				if (real_friction_factor < P_DOUBLE_EPS)
				{
					return 0.0f;
				}
				IVP_DOUBLE max_len_in_x_direction = IVP_MINIMAL_REAL_FRICTION_LEN * effective_friction / real_friction_factor;
				IVP_U_Float_Point friction_vec1 = default;

				IVP_Impact_Solver_Long_Term info_this = this.tmp_contact_info;
				friction_vec1.set_multiple(in info_this.span_friction_v[0], this.span_friction_s[0]);
				friction_vec1.add_multiple(in info_this.span_friction_v[1], this.span_friction_s[1]);

				x_in_surface.normize();
				IVP_U_Float_Point x_in_surface_float = default;
				x_in_surface_float.set(in x_in_surface);
				IVP_DOUBLE len_direction_x = friction_vec1.dot_product(in x_in_surface_float);
				IVP_DOUBLE abs_len = IVP_Inline_Math.fabsd(len_direction_x);

				if ((abs_len > max_len_in_x_direction) && true)
				{

					IVP_U_Float_Point vec_full_friction = default;
					vec_full_friction.set(in friction_vec1);
					vec_full_friction.add_multiple(in x_in_surface, -len_direction_x);
					IVP_U_Float_Point vec_second_dir = default;
					vec_second_dir.set_multiple(in x_in_surface, max_len_in_x_direction);
					if (len_direction_x < 0.0f)
					{
						vec_second_dir.mult(-1.0f);
					}
					IVP_U_Float_Point resulting_vec = default;
					resulting_vec.set(in vec_full_friction);
					resulting_vec.add(in vec_second_dir);
					real_world_friction_vec = resulting_vec;
					this.span_friction_s[0] = resulting_vec.dot_product(in info.span_friction_v[0]);
					this.span_friction_s[1] = resulting_vec.dot_product(in info.span_friction_v[1]);
				}
			}
		}

		IVP_U_Float_Point friction_vec = default;

		friction_vec.set_multiple(in info.span_friction_v[0], this.span_friction_s[0]);
		friction_vec.add_multiple(in info.span_friction_v[1], this.span_friction_s[1]);
		real_world_friction_vec.set(in friction_vec);
		return real_world_friction_vec.real_length_plus_normize();
	}

	private IVP_FLOAT get_and_set_real_friction_len(ref IVP_U_Float_Point real_world_friction_vec)
	{
		IVP_Impact_Solver_Long_Term info = this.tmp_contact_info;
		real_world_friction_vec.set_multiple(in info.span_friction_v[0], this.span_friction_s[0]);
		real_world_friction_vec.add_multiple(in info.span_friction_v[1], this.span_friction_s[1]);

		IVP_DOUBLE len_of_spring = real_world_friction_vec.real_length_plus_normize();

		if (this.two_friction_values == IVP_TRUE)
		{
			return two_values_friction(ref real_world_friction_vec);
		}

		return len_of_spring;
	}

	internal void static_friction_single(IVP_Event_Sim es, IVP_FLOAT desired_gap, IVP_FLOAT speedup_factor)
	{
		IVP_Impact_Solver_Long_Term info = this.tmp_contact_info;
		IVP_DOUBLE closing_speed = info.get_closing_speed();
		IVP_DOUBLE gap_diff = desired_gap - this.get_gap_length();
		IVP_DOUBLE a = IVP_Friction_Solver.calc_desired_gap_speed(closing_speed, gap_diff, speedup_factor);
		IVP_DOUBLE b = info.virtual_mass;
		IVP_DOUBLE impulse = a * b;

		if (impulse > 0.0f)
		{
			this.now_friction_pressure = impulse * es.i_delta_time;
			IVP_Friction_Solver.apply_impulse(info, impulse);
		}
		else
		{
			this.now_friction_pressure = 0.0f;
		}
	}

	internal IVP_FLOAT friction_force_local_constraint_2d(IVP_Event_Sim es)
	{
		IVP_Impact_Solver_Long_Term info = this.tmp_contact_info;
		IVP_DOUBLE maximum_impulse_force = this.real_friction_factor * this.now_friction_pressure * es.delta_time;
		if (maximum_impulse_force < P_FLOAT_RES)
			return 0.0f;

		IVP_Solver_Core_Reaction tcb = new IVP_Solver_Core_Reaction();
		IVP_U_Float_Point impulses = default;
		IVP_DOUBLE square_impulse;
		IVP_Core core_a = info.contact_core[0];
		IVP_Core core_b = info.contact_core[1];

		fixed (IVP_U_Float_Point* span_friction_v = &info.span_friction_v[0])
		{
			tcb.init_reaction_solver_translation_ws(core_a, core_b, ref info.contact_point_ws, ref span_friction_v[0], ref span_friction_v[1], ref Unsafe.NullRef<IVP_U_Float_Point>());

			IVP_DOUBLE a = span_friction_s[0] * es.i_delta_time - tcb.delta_velocity_ds.k[0];
			IVP_DOUBLE b = span_friction_s[1] * es.i_delta_time - tcb.delta_velocity_ds.k[1];

			ref IVP_U_Matrix3 tpm = ref tcb.m_velocity_ds_f_impulse_ds;

			Span<IVP_DOUBLE> inv_mat2x2 = stackalloc IVP_DOUBLE[4];

			IVP_DOUBLE tpm00 = tpm.get_elem(0, 0);
			IVP_DOUBLE tpm01 = tpm.get_elem(0, 1);
			IVP_DOUBLE tpm10 = tpm.get_elem(1, 0);
			IVP_DOUBLE tpm11 = tpm.get_elem(1, 1);

			IVP_RETURN_TYPE ret = IVP_Inline_Math.invert_2x2_matrix(tpm00, tpm01, tpm01, tpm11, ref inv_mat2x2[0], ref inv_mat2x2[1], ref inv_mat2x2[2], ref inv_mat2x2[3]);
			if (ret != IVP_OK)
				return 0.0f;

			impulses.k[0] = inv_mat2x2[0] * a + inv_mat2x2[1] * b;
			impulses.k[1] = inv_mat2x2[2] * a + inv_mat2x2[3] * b;

			square_impulse = impulses.k[0] * impulses.k[0] + impulses.k[1] * impulses.k[1];

			if (square_impulse > maximum_impulse_force * maximum_impulse_force)
			{
				IVP_DOUBLE isum_impulse = IVP_Inline_Math.isqrt_float(square_impulse);
				IVP_DOUBLE f = maximum_impulse_force * isum_impulse;
				impulses.k[0] *= f;
				impulses.k[1] *= f;
			}

			tcb.exert_impulse_dim2(core_a, core_b, ref impulses);
		}

		IVP_FLOAT e = square_impulse * es.delta_time * es.delta_time;
		e *= (span_friction_s[0] * span_friction_s[0] + span_friction_s[1] * span_friction_s[1]);
		e = 0.5f * IVP_Inline_Math.ivp_sqrtf(e);
		IVP_FLOAT diff_e = e - this.old_energy_dynamic_fr;
		this.old_energy_dynamic_fr = e;
		return diff_e;
	}

	internal void friction_force_local_constraint_1d(IVP_Event_Sim es)
	{
		IVP_U_Float_Point world_offset_contact = default;
		IVP_DOUBLE spring_len = get_and_set_real_friction_len(ref world_offset_contact);

		IVP_Core[] core = new IVP_Core[2];
		core[0] = this.get_synapse(0).get_object().friction_core;
		core[1] = this.get_synapse(1).get_object().friction_core;

		IVP_DOUBLE maximum_impulse_force = this.now_friction_pressure * this.real_friction_factor *
			es.delta_time;

		int i;
		Span<IVP_U_Float_Point> world_speed = stackalloc IVP_U_Float_Point[2];
		for (i = 0; i < 2; i++)
		{
			IVP_Core c = core[i];
			if (c.physical_unmoveable == IVP_FALSE)
			{
				c.get_surface_speed(in tmp_contact_info.contact_point_cs[i], ref world_speed[i]);
			}
			else
			{
				world_speed[i].set_to_zero();
			}
		}

		IVP_U_Float_Point rel_world_speed = default;
		rel_world_speed.subtract(in world_speed[0], in world_speed[1]);

		IVP_DOUBLE now_speed_direction = world_offset_contact.dot_product(in rel_world_speed);

		Span<IVP_U_Float_Point> translation_vec = stackalloc IVP_U_Float_Point[2];
		Span<IVP_U_Float_Point> rotation_vec = stackalloc IVP_U_Float_Point[2];
		Span<IVP_U_Float_Point> push_core_vec = stackalloc IVP_U_Float_Point[2];
		IVP_DOUBLE speed_change_on_push = 0.0f;
		IVP_DOUBLE sign = 1.0f;

		for (i = 0; i < 2; i++)
		{
			IVP_Core c = core[i];

			translation_vec[i].set_to_zero();
			rotation_vec[i].set_to_zero();

			if (c.physical_unmoveable == IVP_FALSE)
			{
				ref IVP_U_Matrix mat = ref c.m_world_f_core_last_psi;

				IVP_U_Float_Point push_world_vec = default;
				push_world_vec.set(in world_offset_contact);
				push_world_vec.mult(sign);
				mat.vimult3(in push_world_vec, ref push_core_vec[i]);
				IVP_U_Float_Point test_trans = default, test_rot = default;
				c.test_push_core(in tmp_contact_info.contact_point_cs[i], in push_core_vec[i], in push_world_vec, ref test_trans, ref test_rot);
				translation_vec[i].set(in test_trans);
				rotation_vec[i].set(in test_rot);
				IVP_U_Float_Point test_world = default;
				c.get_surface_speed_on_test(in tmp_contact_info.contact_point_cs[i], in test_trans, in test_rot, ref test_world);
				speed_change_on_push += test_world.dot_product(in push_world_vec);
			}
			sign *= -1.0f;
		}

		IVP_DOUBLE desired_speed = spring_len * es.delta_time;
		IVP_DOUBLE diff_speed = desired_speed - now_speed_direction;

		IVP_DOUBLE push_val;
		if (speed_change_on_push > P_DOUBLE_EPS)
		{
			push_val = diff_speed / speed_change_on_push;
		}
		else
		{
			return;
		}

		if (IVP_Inline_Math.fabsd(push_val) > maximum_impulse_force)
		{
			push_val = maximum_impulse_force;
		}

		for (i = 0; i < 2; i++)
		{
			IVP_Core c = core[i];

			if (c.physical_unmoveable == IVP_FALSE)
			{
				c.speed.add_multiple(in translation_vec[i], push_val);
				c.rot_speed.add_multiple(in rotation_vec[i], push_val);
			}
		}
	}

	internal IVP_FLOAT get_possible_friction_slide_way(IVP_Event_Sim es)
	{
		IVP_FLOAT way_passed_through_pressure;
		way_passed_through_pressure = now_friction_pressure * real_friction_factor * inv_virt_mass_mindist_no_dir;
		return way_passed_through_pressure;
	}

	internal void calc_pretension(IVP_FLOAT len)
	{
		IVP_DOUBLE qlen_of_spring = span_friction_s[0] * span_friction_s[0] + span_friction_s[1] * span_friction_s[1];
		if (qlen_of_spring > len * len + P_FLOAT_RES)
		{
			IVP_DOUBLE ilen_of_spring = IVP_Inline_Math.isqrt_float(qlen_of_spring);
			this.integrated_destroyed_energy += (qlen_of_spring * ilen_of_spring - len) * real_friction_factor * now_friction_pressure;
			IVP_DOUBLE percent_of_old = len * ilen_of_spring;
			span_friction_s[0] *= percent_of_old;
			span_friction_s[1] *= percent_of_old;
			this.cp_status = IVP_CPBS_NEEDS_RECHECK;
		}
	}

	internal void ease_the_friction_force(ref IVP_U_Float_Point ease_diff_vec)
	{
		IVP_Impact_Solver_Long_Term info = tmp_contact_info;
		this.span_friction_s[0] += ease_diff_vec.dot_product(in info.span_friction_v[0]);
		this.span_friction_s[1] += ease_diff_vec.dot_product(in info.span_friction_v[1]);
		return;
	}

	protected virtual void Destruct()
	{
		IVP_Environment env = get_synapse(0).get_object().get_environment();

		IVP_Synapse_Friction syn0 = get_synapse(0);
		syn0.get_object().get_surface_manager().remove_reference_to_ledge(syn0.edge->get_compact_ledge());
		IVP_Synapse_Friction syn1 = get_synapse(1);
		syn1.get_object().get_surface_manager().remove_reference_to_ledge(syn1.edge->get_compact_ledge());
		{
			IVP_Event_Friction event_friction = new IVP_Event_Friction();
			event_friction.environment = env;

			IVP_Real_Object obj0 = get_synapse(0).l_obj;
			IVP_Real_Object obj1 = get_synapse(1).l_obj;
			IVP_Contact_Situation contact_situation = new IVP_Contact_Situation();
			contact_situation.objects[0] = obj0;
			contact_situation.objects[1] = obj1;

			contact_situation.compact_edges[0] = get_synapse(0).edge;
			contact_situation.compact_edges[1] = get_synapse(1).edge;

			event_friction.contact_situation = contact_situation;

			event_friction.friction_handle = this;
			event_friction.environment.fire_event_friction_deleted(event_friction);
			{
				if (obj0.flags.collision_listener_exists != 0)
				{
					IVP_Cluster_Manager clus_man = env.get_cluster_manager();
					clus_man.fire_event_friction_deleted(obj0, event_friction);
				}
				if (obj1.flags.collision_listener_exists != 0)
				{
					IVP_Cluster_Manager clus_man = env.get_cluster_manager();
					clus_man.fire_event_friction_deleted(obj1, event_friction);
				}
			}
		}
		{
			get_synapse(0).remove_friction_synapse_from_object();
			get_synapse(1).remove_friction_synapse_from_object();
		}
	}

	internal void Delete() => Destruct();

	internal void calc_virtual_mass_of_mindist()
	{
		IVP_Material[] mtl = new IVP_Material[2];
		get_material_info(mtl);
		if (mtl[0].second_friction_x_enabled != IVP_FALSE || mtl[1].second_friction_x_enabled != IVP_FALSE)
		{
			this.two_friction_values = IVP_TRUE;
		}

		IVP_Core[] core = new IVP_Core[2];
		for (int i = 0; i < 2; i++)
		{
			core[i] = get_synapse(i).get_object().get_core();
		}
		IVP_DOUBLE virt_mass_mindist_no_dir;
		if (core[0].physical_unmoveable != IVP_FALSE || core[0].pinned != IVP_FALSE)
		{
			virt_mass_mindist_no_dir = core[1].calc_virt_mass_worst_case(in tmp_contact_info.contact_point_cs[1]);
		}
		else
		{
			if (core[1].physical_unmoveable != IVP_FALSE || core[1].pinned != IVP_FALSE)
			{
				virt_mass_mindist_no_dir = core[0].calc_virt_mass_worst_case(in tmp_contact_info.contact_point_cs[0]);
			}
			else
			{
				Span<IVP_DOUBLE> vmass_no_dir = stackalloc IVP_DOUBLE[2];
				for (int j = 0; j < 2; j++)
				{
					vmass_no_dir[j] = core[j].calc_virt_mass_worst_case(in tmp_contact_info.contact_point_cs[j]);
				}
				virt_mass_mindist_no_dir = (vmass_no_dir[0] * vmass_no_dir[1]) / (vmass_no_dir[0] + vmass_no_dir[1]);
			}
		}
		this.inv_virt_mass_mindist_no_dir = 1.0f / virt_mass_mindist_no_dir;
	}

	internal IVP_BOOL is_same_as(IVP_Mindist md2)
	{
		IVP_Synapse_Friction sy00 = this.get_synapse(0);
		IVP_Synapse_Friction sy01 = this.get_synapse(1);
		IVP_Synapse_Real sy10 = md2.get_synapse(0);
		IVP_Synapse_Real sy11 = md2.get_synapse(1);

		if (sy00.l_obj == sy10.l_obj && sy01.l_obj == sy11.l_obj)
		{
			if (sy00.is_same_as(sy10) != IVP_FALSE && sy01.is_same_as(sy11) != IVP_FALSE)
			{
				return IVP_TRUE;
			}
		}
		if (sy01.l_obj == sy10.l_obj && sy00.l_obj == sy11.l_obj)
		{
			if (sy01.is_same_as(sy10) != IVP_FALSE && sy00.is_same_as(sy11) != IVP_FALSE)
			{
				return IVP_TRUE;
			}
		}
		return IVP_FALSE;
	}
}

public partial class IVP_Friction_Core_Pair
{
	public IVP_FLOAT get_sum_slide_way(IVP_Event_Sim es)
	{
		IVP_FLOAT sum = 0.0f;
		for (int i = fr_dists.len() - 1; i >= 0; i--)
		{
			IVP_Contact_Point my_fr = fr_dists.element_at(i);
			sum += my_fr.get_possible_friction_slide_way(es);
		}
		return sum * es.delta_time * es.delta_time;
	}

	public void pair_calc_friction_forces(IVP_Event_Sim es)
	{
		IVP_FLOAT max_local_spring_len = get_sum_slide_way(es);

		IVP_FLOAT sum_delta_energy = 0.0f;

		for (int k = fr_dists.len() - 1; k >= 0; k--)
		{
			IVP_Contact_Point my_fr = fr_dists.element_at(k);
			my_fr.calc_pretension(max_local_spring_len);

			if (my_fr.two_friction_values != IVP_TRUE)
			{
				sum_delta_energy += my_fr.friction_force_local_constraint_2d(es);
			}
			else
			{
				my_fr.friction_force_local_constraint_1d(es);
			}
		}

		if ((sum_delta_energy > 0.0f))
		{
			integrated_anti_energy += sum_delta_energy;
		}
	}

	public int number_of_pair_dists()
	{
		return fr_dists.len();
	}

	public void add_fr_dist_obj_pairs(IVP_Contact_Point dist)
	{
		fr_dists.add(dist);
	}

	public void del_fr_dist_obj_pairs(IVP_Contact_Point dist)
	{
		fr_dists.remove(dist);
	}

	public int check_all_fr_mindists_to_be_valid(IVP_Friction_System my_fs)
	{
		int total_number_remaining = this.fr_dists.len();
		for (int k = fr_dists.len() - 1; k >= 0; k--)
		{
			IVP_Contact_Point my_dist = this.fr_dists.element_at(k);
			my_dist.recalc_friction_s_vals();
			IVP_Impact_Solver_Long_Term info = my_dist.tmp_contact_info;
			my_dist.read_materials_for_contact_situation(info);

			if (info.friction_is_broken == IVP_TRUE)
			{
				total_number_remaining--;
				my_fs.delete_friction_distance(my_dist);
			}
		}

		return total_number_remaining;
	}

	public void remove_energy_gained_by_real_friction()
	{
		integrated_anti_energy *= objs[0].environment.get_integrated_energy_damp();
		if (integrated_anti_energy < 0.0f)
		{
			return;
		}
		if (objs[0].car_wheel != null || objs[1].car_wheel != null)
		{
			return;
		}

		IVP_DOUBLE amount_energy_destr;
		amount_energy_destr = destroy_mutual_energy(integrated_anti_energy);
		objs[0].environment.get_statistic_manager().sum_energy_destr += amount_energy_destr;
		integrated_anti_energy -= amount_energy_destr;
	}

	private IVP_FLOAT destroy_mutual_energy(IVP_FLOAT d_e)
	{
		IVP_Mutual_Energizer mutual_energizer_stack = new IVP_Mutual_Energizer();
		mutual_energizer_stack.init_mutual_energizer(objs[0], objs[1]);

		mutual_energizer_stack.calc_energy_potential();
		IVP_DOUBLE max_energy_to_destroy = MAX_ENERGY_DESTROY * mutual_energizer_stack.whole_mutual_energy;
		if (d_e > max_energy_to_destroy)
		{
			d_e = max_energy_to_destroy;
		}
		if (mutual_energizer_stack.whole_mutual_energy < P_DOUBLE_EPS)
		{
			return 0.0f;
		}
		IVP_DOUBLE percent_energy_to_destroy = d_e / mutual_energizer_stack.whole_mutual_energy;

		mutual_energizer_stack.destroy_percent_energy(percent_energy_to_destroy);
		return d_e;
	}

	public IVP_Friction_Core_Pair()
	{
		last_impact_time_pair = -1000.0f;
		integrated_anti_energy = 0.0f;
		next_ease_nr_psi = 1;
	}
}

public unsafe partial class IVP_Friction_Solver
{
	public static void ease_two_mindists(IVP_Contact_Point dist0, IVP_Contact_Point dist1,
		ref IVP_U_Float_Point ease_diff_vec0, ref IVP_U_Float_Point ease_diff_vec1,
		IVP_FLOAT ease_factor)
	{
		IVP_Core rev_core = dist0.get_synapse(0).l_obj.physical_core;

		IVP_FLOAT reverse_factor;
		if (rev_core != dist1.get_synapse(0).l_obj.physical_core)
		{
			reverse_factor = -1.0f;
		}
		else
		{
			reverse_factor = 1.0f;
		}

		IVP_Impact_Solver_Long_Term info0 = dist0.tmp_contact_info;
		IVP_Impact_Solver_Long_Term info1 = dist1.tmp_contact_info;

		IVP_U_Float_Point world_vec0 = default, world_vec1 = default;
		world_vec0.set_multiple(in info0.span_friction_v[0], dist0.span_friction_s[0]);
		world_vec0.add_multiple(in info0.span_friction_v[1], dist0.span_friction_s[1]);

		world_vec1.set_multiple(in info1.span_friction_v[0], dist1.span_friction_s[0]);
		world_vec1.add_multiple(in info1.span_friction_v[1], dist1.span_friction_s[1]);

		ref IVP_U_Point world_point_0 = ref info0.contact_point_ws;
		ref IVP_U_Point world_point_1 = ref info1.contact_point_ws;

		IVP_U_Float_Point world_connection = default;
		world_connection.subtract(in world_point_0, in world_point_1);

		world_connection.fast_normize();

		IVP_U_Float_Point ease_part0 = default, ease_part1 = default;
		IVP_DOUBLE part_val0 = world_connection.dot_product(in world_vec0);
		IVP_DOUBLE part_val1 = world_connection.dot_product(in world_vec1);

		ease_part0.set_multiple(in world_connection, part_val0);
		ease_part1.set_multiple(in world_connection, part_val1 * reverse_factor);

		IVP_U_Float_Point optimal_vec = default;
		optimal_vec.add(in ease_part0, in ease_part1);
		optimal_vec.mult(0.5f);

		IVP_U_Float_Point diff_vec0 = default, diff_vec1 = default;
		diff_vec0.inline_subtract_and_mult(in optimal_vec, in ease_part0, ease_factor);
		diff_vec1.inline_subtract_and_mult(in optimal_vec, in ease_part1, ease_factor * reverse_factor);

		ease_diff_vec0.add(in diff_vec0);
		ease_diff_vec1.add(in diff_vec1);
	}

	public static void ease_friction_pair(IVP_Friction_Core_Pair my_pair, IVP_U_Memory my_mem)
	{

		int total_n = my_pair.number_of_pair_dists();
		IVP_Contact_Point[] all_my_dists = new IVP_Contact_Point[total_n];

		IVP_DOUBLE easing_factor = 1.0f / ((IVP_DOUBLE)total_n + P_DOUBLE_EPS);

		Span<IVP_U_Float_Point> ease_diff_force_vec_stack = stackalloc IVP_U_Float_Point[total_n];

		int i = 0;
		for (i = my_pair.fr_dists.len() - 1; i >= 0; i--)
		{
			IVP_Contact_Point fr_dist = my_pair.fr_dists.element_at(i);
			all_my_dists[i] = fr_dist;
			ease_diff_force_vec_stack[i].set_to_zero();
		}

		for (i = 0; i < total_n - 1; i++)
		{
			IVP_Contact_Point fr_dist = all_my_dists[i];
			if ((fr_dist.now_friction_pressure > P_DOUBLE_EPS) || true)
			{
				for (int j = i + 1; j < total_n; j++)
				{
					IVP_Contact_Point fr_dist2 = all_my_dists[j];
					if ((fr_dist2.now_friction_pressure > P_DOUBLE_EPS) || true)
					{
						IVP_DOUBLE dir_conform = fr_dist.get_lt().surf_normal.dot_product(in fr_dist2.get_lt().surf_normal);

						dir_conform = IVP_Inline_Math.fabsd(dir_conform) - 1.0f;
						dir_conform = IVP_Inline_Math.fabsd(dir_conform);
						if ((dir_conform < 1E-3f) || false)
						{
							ease_two_mindists(fr_dist2, fr_dist, ref ease_diff_force_vec_stack[j], ref ease_diff_force_vec_stack[i], easing_factor);
						}
						else
						{
						}
					}
				}
			}
		}

		if (true)
		{
			for (i = 0; i < total_n; i++)
			{
				IVP_Contact_Point fr_dist = all_my_dists[i];
				if ((fr_dist.now_friction_pressure > P_DOUBLE_EPS) || true)
				{
					fr_dist.ease_the_friction_force(ref ease_diff_force_vec_stack[i]);
				}
			}
		}
	}

	public IVP_Friction_Solver(IVP_Friction_System fri_sys, IVP_Event_Sim es_in)
	{
		l_environment = fri_sys.l_environment;
		es = es_in;

		IVP_U_Memory my_mem = fri_sys.l_environment.get_memory_manager();
		dist_change_mat.columns = fri_sys.friction_dist_number - fri_sys.complex_not_necessary_number;
		dist_change_mat.calc_aligned_row_len();

		dist_change_mat.matrix_values = (IVP_DOUBLE*)my_mem.get_mem((uint)((dist_change_mat.aligned_row_len * dist_change_mat.columns + IVP_VECFPU_SIZE - 1) * sizeof(IVP_DOUBLE)));
		dist_change_mat.desired_vector = (IVP_DOUBLE*)my_mem.get_mem((uint)(dist_change_mat.aligned_row_len * sizeof(IVP_DOUBLE)));
		dist_change_mat.result_vector = (IVP_DOUBLE*)my_mem.get_mem((uint)(dist_change_mat.aligned_row_len * sizeof(IVP_DOUBLE)));
		dist_change_mat.align_matrix_values();
	}
}

public partial class IVP_Friction_System
{
	public void calc_friction_forces(IVP_Event_Sim es)
	{
		for (int i = fr_pairs_of_objs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair my_pair = fr_pairs_of_objs.element_at(i);
			my_pair.pair_calc_friction_forces(es);
		}
	}

	public void ease_friction_forces()
	{
		IVP_Friction_System fs = this;
		for (int i = fr_pairs_of_objs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair my_pairs = fr_pairs_of_objs.element_at(i);
			my_pairs.next_ease_nr_psi--;
			if (my_pairs.next_ease_nr_psi == 0)
			{
				IVP_Friction_Solver.ease_friction_pair(my_pairs, fs.l_environment.get_memory_manager());
				my_pairs.next_ease_nr_psi = IVP_EASE_EVERY_NTH_PSI;
			}
		}
	}

	public void delete_friction_distance(IVP_Contact_Point old_dist)
	{
		IVP_Core core0, core1;
		core0 = old_dist.synapse[0].l_obj.get_core();
		core1 = old_dist.synapse[1].l_obj.get_core();

		core0.reset_freeze_check_values();
		core1.reset_freeze_check_values();

		this.remove_dist_from_system(old_dist);
		if (this.dist_removed_update_pair_info(old_dist) == IVP_TRUE)
		{
			this.union_find_necessary = IVP_TRUE;
		}
		IVP_Friction_Info_For_Core fr_info0, fr_info1;
		fr_info0 = core0.get_friction_info(this);
		fr_info1 = core1.get_friction_info(this);

		fr_info0.friction_info_delete_friction_dist(old_dist);
		if (fr_info0.dist_number() == 0)
		{
			core0.delete_friction_info(fr_info0);
			this.remove_core_from_system(core0);
			core0.sim_unit_of_core.union_find_needed_for_sim_unit = IVP_TRUE;
		}
		fr_info1.friction_info_delete_friction_dist(old_dist);
		if (fr_info1.dist_number() == 0)
		{
			core1.delete_friction_info(fr_info1);
			this.remove_core_from_system(core1);
			core1.sim_unit_of_core.union_find_needed_for_sim_unit = IVP_TRUE;
		}

		for (int i = 0; i < 0; i++)
		{
			IVP_Synapse_Friction my_syn = old_dist.get_synapse(i);
			if (my_syn.prev != null)
			{
				my_syn.prev.next = my_syn.next;
			}
			else
			{
				my_syn.l_obj.friction_synapses = my_syn.get_next();
			}
			if (my_syn.next != null)
			{
				my_syn.next.prev = my_syn.prev;
			}
		}

		old_dist.Delete();
	}

	public void apply_real_friction(IVP_Event_Sim es)
	{

		this.calc_friction_forces(es);
		this.ease_friction_forces();
	}

	public void fusion_friction_systems(IVP_Friction_System second_sys)
	{
		IVP_Friction_System first_sys = this;

		IVP_Simulation_Unit s1, s2;
		s1 = first_sys.cores_of_friction_system.element_at(0).sim_unit_of_core;
		s2 = second_sys.cores_of_friction_system.element_at(0).sim_unit_of_core;

		IVP_Contact_Point my_dist, next_dist;
		my_dist = second_sys.get_first_friction_dist();

		IVP_Core a_core_from_second;

		while (my_dist != null)
		{
			next_dist = second_sys.get_next_friction_dist(my_dist);
			second_sys.remove_dist_from_system(my_dist);
			second_sys.dist_removed_update_pair_info(my_dist);
			first_sys.add_dist_to_system(my_dist);
			first_sys.dist_added_update_pair_info(my_dist);
			my_dist = next_dist;
		}

		a_core_from_second = second_sys.moveable_cores_of_friction_system.element_at(0);

		for (int n = second_sys.cores_of_friction_system.len() - 1; n >= 0; n--)
		{
			IVP_Core obj1 = second_sys.cores_of_friction_system.element_at(n);
			IVP_Friction_Info_For_Core fr_info0, fr_info1;
			fr_info1 = obj1.get_friction_info(second_sys);
			if ((fr_info0 = obj1.get_friction_info(first_sys)) != null)
			{
				fr_info1 = obj1.get_friction_info(second_sys);
				for (int m = fr_info1.friction_springs.len() - 1; m >= 0; m--)
				{
					my_dist = fr_info1.friction_springs.element_at(m);
					fr_info0.friction_info_insert_friction_dist(my_dist);
					fr_info1.friction_info_delete_friction_dist(my_dist);
				}
				obj1.delete_friction_info(fr_info1);
			}
			else
			{
				obj1.unlink_friction_info(fr_info1);
				fr_info1.l_friction_system = first_sys;
				obj1.add_friction_info(fr_info1);
				second_sys.remove_core_from_system(obj1);
				first_sys.add_core_to_system(obj1);
			}
		}

		second_sys.Delete();
	}

	public void add_fr_pair(IVP_Friction_Core_Pair pair)
	{
		fr_pairs_of_objs.add(pair);
	}

	public void del_fr_pair(IVP_Friction_Core_Pair pair)
	{
		fr_pairs_of_objs.remove(pair);
	}

	public IVP_Friction_Core_Pair get_pair_info_for_objs(IVP_Core core0, IVP_Core core1)
	{
		for (int i = fr_pairs_of_objs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair my_pair = fr_pairs_of_objs.element_at(i);
			if ((my_pair.objs[0] == core0) || (my_pair.objs[1] == core0))
			{
				if ((my_pair.objs[0] == core1) || (my_pair.objs[1] == core1))
					return my_pair;
			}
		}
		return null;
	}

	public IVP_Core union_find_fr_sys()
	{
		IVP_Friction_System fr_sys = this;

		for (int k = fr_sys.cores_of_friction_system.len() - 1; k >= 0; k--)
		{
			IVP_Core obje = fr_sys.cores_of_friction_system.element_at(k);
			obje.tmp.union_find_father = null;
		}

		for (int l = fr_sys.fr_pairs_of_objs.len() - 1; l >= 0; l--)
		{
			IVP_Friction_Core_Pair fr_pair = fr_sys.fr_pairs_of_objs.element_at(l);
			IVP_Core obj0, obj1;
			obj0 = fr_pair.objs[0];
			obj1 = fr_pair.objs[1];
			if (obj0.physical_unmoveable != IVP_FALSE || obj1.physical_unmoveable != IVP_FALSE)
			{
				continue;
			}
			obj0 = obj0.union_find_get_father();
			obj1 = obj1.union_find_get_father();
			if (obj0 != obj1)
			{
				obj1.tmp.union_find_father = obj0;
			}
		}

		IVP_Core first_father = null, second_father = null;

		for (int i1 = fr_sys.cores_of_friction_system.len() - 1; i1 >= 0; i1--)
		{
			IVP_Core obj = fr_sys.cores_of_friction_system.element_at(i1);
			if (obj.physical_unmoveable == IVP_FALSE)
			{
				first_father = obj.union_find_get_father();
			}
		}

		for (int i2 = fr_sys.cores_of_friction_system.len() - 1; i2 >= 0; i2--)
		{
			IVP_Core obj = fr_sys.cores_of_friction_system.element_at(i2);
			if (obj.physical_unmoveable != IVP_FALSE)
			{
				continue;
			}
			IVP_Core test_father = obj.union_find_get_father();
			if (test_father != first_father)
			{
				second_father = test_father;
			}
		}

		return second_father;
	}

	public void split_friction_system(IVP_Core split_father)
	{
		IVP_Friction_System fr_sys = this;

		IVP_Friction_System new_fr_sys = new IVP_Friction_System(l_environment);

		{
			for (int j = fr_sys.cores_of_friction_system.len() - 1; j >= 0; j--)
			{
				IVP_Core obj = fr_sys.cores_of_friction_system.element_at(j);
				if (obj.physical_unmoveable != IVP_FALSE)
				{
					IVP_Friction_Info_For_Core fr_i = new IVP_Friction_Info_For_Core();
					fr_i.l_friction_system = new_fr_sys;
					new_fr_sys.add_core_to_system(obj);
					obj.add_friction_info(fr_i);
				}
				else
				{
					if (obj.union_find_get_father() == split_father)
					{
						fr_sys.remove_core_from_system(obj);
						new_fr_sys.add_core_to_system(obj);
						IVP_Friction_Info_For_Core fr_i = obj.get_friction_info(fr_sys);
						fr_i.l_friction_system = new_fr_sys;
					}
				}
			}
		}

		{
			for (int n = fr_sys.fr_pairs_of_objs.len() - 1; n >= 0; n--)
			{
				IVP_Friction_Core_Pair fr_pair = fr_sys.fr_pairs_of_objs.element_at(n);
				IVP_Core robj = fr_pair.objs[0];
				IVP_Core robj2 = fr_pair.objs[1];
				IVP_Friction_Info_For_Core fr_i_old = null, fr_i_new = null;
				if (robj.physical_unmoveable != IVP_FALSE)
				{
					IVP_Core ct;
					ct = robj2;
					robj2 = robj;
					robj = ct;
				}
				if (robj2.physical_unmoveable != IVP_FALSE)
				{
					fr_i_old = robj2.get_friction_info(fr_sys);
					fr_i_new = robj2.get_friction_info(new_fr_sys);
				}

				if (robj.union_find_get_father() == split_father)
				{
					fr_sys.del_fr_pair(fr_pair);
					new_fr_sys.add_fr_pair(fr_pair);
					for (int k = fr_pair.fr_dists.len() - 1; k >= 0; k--)
					{
						IVP_Contact_Point fr_dist = fr_pair.fr_dists.element_at(k);
						int found_mine = 0;
						IVP_Contact_Point mindist;
						for (mindist = fr_sys.get_first_friction_dist(); mindist != null; mindist = fr_sys.get_next_friction_dist(mindist))
						{
							if (mindist == fr_dist)
							{
								found_mine = 1;
							}
						}
						if (found_mine == 0)
						{
							throw ivp_fatal_error();
						}
						fr_sys.remove_dist_from_system(fr_dist);
						new_fr_sys.add_dist_to_system(fr_dist);
						if (fr_i_old != null)
						{
							fr_i_old.friction_info_delete_friction_dist(fr_dist);
							fr_i_new.friction_info_insert_friction_dist(fr_dist);
						}
					}
				}
			}
		}

		{
			for (int l = fr_sys.cores_of_friction_system.len() - 1; l >= 0; l--)
			{
				IVP_Core obj = fr_sys.cores_of_friction_system.element_at(l);
				if (obj.physical_unmoveable != IVP_FALSE)
				{
					IVP_Friction_Info_For_Core fr_i_new = obj.get_friction_info(new_fr_sys);
					IVP_Friction_Info_For_Core fr_i_old = obj.get_friction_info(fr_sys);
					if (fr_i_new.dist_number() == 0)
					{
						obj.delete_friction_info(fr_i_new);
						new_fr_sys.remove_core_from_system(obj);
					}
					if (fr_i_old.dist_number() == 0)
					{
						obj.delete_friction_info(fr_i_old);
						fr_sys.remove_core_from_system(obj);
					}
				}
			}
		}

		if (new_fr_sys.friction_obj_number < 2)
		{
			IVP_Core obj = new_fr_sys.cores_of_friction_system.element_at(0);
			IVP_Friction_Info_For_Core fr_i = obj.get_friction_info(new_fr_sys);
			obj.delete_friction_info(fr_i);
			fr_i = null;
			new_fr_sys.Delete();
			return;
		}
		if (fr_sys.friction_obj_number < 2)
		{
			IVP_Core obj = fr_sys.cores_of_friction_system.element_at(0);
			IVP_Friction_Info_For_Core fr_i = obj.get_friction_info(fr_sys);
			obj.delete_friction_info(fr_i);
			fr_i = null;
			fr_sys.Delete();
			return;
		}
		{
			IVP_Core obj = fr_sys.union_find_fr_sys();
			if (obj != null)
			{
				fr_sys.split_friction_system(obj);
			}
		}
	}

	public virtual void reset_time(IVP_Time offset)
	{
		for (int i = fr_pairs_of_objs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair fr_pair = fr_pairs_of_objs.element_at(i);
			for (int c = fr_pair.fr_dists.len() - 1; c >= 0; c--)
			{
				IVP_Contact_Point my_dist = fr_pair.fr_dists.element_at(c);
				my_dist.reset_time(offset);
			}
		}
	}

	public void remove_energy_gained_by_real_friction()
	{
		for (int i = fr_pairs_of_objs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair my_pair = fr_pairs_of_objs.element_at(i);
			my_pair.remove_energy_gained_by_real_friction();
		}
	}

	public void clear_integrated_anti_energy()
	{
		for (int k = fr_pairs_of_objs.len() - 1; k >= 0; k--)
		{
			IVP_Friction_Core_Pair my_pair = fr_pairs_of_objs.element_at(k);
			my_pair.integrated_anti_energy = 0.0f;
		}
	}

	public IVP_Friction_Core_Pair find_pair_of_cores(IVP_Core core0, IVP_Core core1)
	{
		for (int m = fr_pairs_of_objs.len() - 1; m >= 0; m--)
		{
			IVP_Friction_Core_Pair my_pair = fr_pairs_of_objs.element_at(m);
			if (((my_pair.objs[0] == core0) && (my_pair.objs[1] == core1)) || ((my_pair.objs[0] == core1) && (my_pair.objs[1] == core0)))
			{
				return my_pair;
			}
		}
		return null;
	}

	public virtual IVP_FLOAT get_minimum_simulation_frequency()
	{
		return 1.0f;
	}

	public virtual IVP_U_Vector<IVP_Core> get_associated_controlled_cores()
	{
		return moveable_cores_of_friction_system;
	}

	public virtual void do_simulation_controller(IVP_Event_Sim es, IVP_U_Vector<IVP_Core> core_list)
	{
		if ((friction_dist_number <= 1) && true)
		{
			IVP_Contact_Point cp = this.get_first_friction_dist();

			IVP_FLOAT max_local_spring_len = cp.get_possible_friction_slide_way(es) * es.delta_time * es.delta_time;

			cp.calc_pretension(max_local_spring_len);

			if (cp.two_friction_values != IVP_TRUE)
			{
				cp.friction_force_local_constraint_2d(es);
			}
			else
			{
				cp.friction_force_local_constraint_1d(es);
			}

			return;
		}
		apply_real_friction(es);
	}

	public virtual void core_is_going_to_be_deleted_event(IVP_Core core)
	{
	}
}

public partial class IVP_Mutual_Energizer
{
	private IVP_FLOAT calc_impulse_to_reduce_energy_level(IVP_FLOAT speed_pot, IVP_FLOAT inv_mass0, IVP_FLOAT inv_mass1, IVP_FLOAT delta_e)
	{
		delta_e *= 2.0f;
		IVP_DOUBLE divisor = 1.0f / (inv_mass0 + inv_mass1);
		IVP_DOUBLE root = (speed_pot * speed_pot - (inv_mass0 + inv_mass1) * delta_e);
		root = IVP_Inline_Math.fabsd(root);
		root = IVP_Inline_Math.ivp_sqrtf(root);
		IVP_DOUBLE x = (speed_pot - root) * divisor;
		return x;
	}

	public static IVP_FLOAT calc_energy_potential(IVP_FLOAT speed_pot, IVP_FLOAT mass0, IVP_FLOAT mass1, IVP_FLOAT inv_mass0, IVP_FLOAT inv_mass1)
	{
		IVP_DOUBLE x;

		IVP_DOUBLE energy_now = mass1 * speed_pot * speed_pot;

		x = speed_pot / (inv_mass0 + inv_mass1);

		IVP_DOUBLE E0, E1;
		IVP_DOUBLE speed;
		speed = speed_pot - x * inv_mass1;
		E1 = mass1 * speed * speed;

		speed = x * inv_mass0;
		E0 = mass0 * speed * speed;

		IVP_DOUBLE tmp = energy_now + P_DOUBLE_EPS - (E0 + E1);

		return 0.5f * (energy_now - E0 - E1);
	}

	private static void get_rot_inertia(IVP_Core core, ref IVP_U_Float_Point rot_vec_obj, ref IVP_DOUBLE rot_inertia, ref IVP_DOUBLE inv_rot_inertia)
	{
		IVP_U_Float_Point rot_vec_abs = default;
		rot_vec_abs.set_pairwise_mult(in rot_vec_obj, in core.get_rot_inertia());
		rot_inertia = rot_vec_abs.real_length();
		if (rot_inertia < P_DOUBLE_EPS)
		{
			rot_inertia = 1.0f;
			inv_rot_inertia = 1.0f;
		}
		else
		{
			inv_rot_inertia = 1.0f / (rot_inertia);
		}
	}

	public void init_mutual_energizer(IVP_Core core0, IVP_Core core1)
	{
		if (core1.physical_unmoveable != IVP_FALSE || core1.pinned != IVP_FALSE)
		{
			this.core[0] = core1;
			this.core[1] = core0;
		}
		else
		{
			this.core[1] = core1;
			this.core[0] = core0;
		}

		{
			trans_vec_world.subtract(in core[1].speed, in core[0].speed);
			trans_speed_potential = trans_vec_world.real_length_plus_normize();
		}
		{
			IVP_U_Float_Point rot0_world = default; core[0].m_world_f_core_last_psi.vmult3(in core[0].rot_speed, ref rot0_world);
			IVP_U_Float_Point rot1_world = default; core[1].m_world_f_core_last_psi.vmult3(in core[1].rot_speed, ref rot1_world);
			IVP_U_Float_Point rot_vec_world = default; rot_vec_world.subtract(in rot1_world, in rot0_world);

			rot_speed_potential = rot_vec_world.real_length_plus_normize();
			core[0].m_world_f_core_last_psi.vimult3(in rot_vec_world, ref rot_vec_obj[0]);
			rot_vec_world.mult(-1.0f);
			core[1].m_world_f_core_last_psi.vimult3(in rot_vec_world, ref rot_vec_obj[1]);

			get_rot_inertia(core[0], ref rot_vec_obj[0], ref rot_inertia[0], ref inv_rot_inertia[0]);
			get_rot_inertia(core[1], ref rot_vec_obj[1], ref rot_inertia[1], ref inv_rot_inertia[1]);
		}
		{
			trans_inertia[1] = core[1].get_mass();
			inv_trans_inertia[1] = core[1].get_inv_mass();
			if (core[0].physical_unmoveable != IVP_FALSE || core[0].pinned != IVP_FALSE)
			{
				trans_inertia[0] = 10000 * trans_inertia[1];
				inv_trans_inertia[0] = inv_trans_inertia[1] * (1.0f / 10000.0f);
				rot_inertia[0] = 10000 * rot_inertia[1];
				inv_rot_inertia[0] = inv_rot_inertia[1] * (1.0f / 10000.0f);
			}
			else
			{
				trans_inertia[0] = core[0].get_mass();
				inv_trans_inertia[0] = core[0].get_inv_mass();
			}
		}
	}

	public void calc_energy_potential()
	{
		rot_energy_potential = calc_energy_potential(rot_speed_potential, rot_inertia[0], rot_inertia[1], inv_rot_inertia[0], inv_rot_inertia[1]);
		trans_energy_potential = calc_energy_potential(trans_speed_potential, trans_inertia[0], trans_inertia[1], inv_trans_inertia[0], inv_trans_inertia[1]);
		whole_mutual_energy = trans_energy_potential + rot_energy_potential;
	}

	public void destroy_percent_energy(IVP_FLOAT percent_energy_to_destroy)
	{
		IVP_DOUBLE rot_impulse = calc_impulse_to_reduce_energy_level(rot_speed_potential, inv_rot_inertia[0], inv_rot_inertia[1], percent_energy_to_destroy * rot_energy_potential);
		IVP_DOUBLE trans_impulse = calc_impulse_to_reduce_energy_level(trans_speed_potential, inv_trans_inertia[0], inv_trans_inertia[1], percent_energy_to_destroy * trans_energy_potential);
		if (core[0].physical_unmoveable == IVP_FALSE)
		{
			core[0].speed_change.add_multiple(in trans_vec_world, inv_trans_inertia[0] * trans_impulse);
			core[0].rot_speed_change.add_multiple(in rot_vec_obj[0], inv_rot_inertia[0] * rot_impulse);
		}
		trans_vec_world.mult(-1.0f);
		core[1].speed_change.add_multiple(in trans_vec_world, inv_trans_inertia[1] * trans_impulse);
		core[1].rot_speed_change.add_multiple(in rot_vec_obj[1], inv_rot_inertia[1] * rot_impulse);
	}
}

public partial class IVP_Friction_Info_For_Core
{
	public void friction_info_insert_friction_dist(IVP_Contact_Point dist)
	{
		friction_springs.add(dist);
	}

	public void friction_info_delete_friction_dist(IVP_Contact_Point dist)
	{
		friction_springs.remove(dist);
	}

	public int dist_number()
	{
		return friction_springs.len();
	}
}

public partial class IVP_Core
{
	public IVP_Core union_find_get_father()
	{
		IVP_Core obj = this;
		IVP_Core on_top = obj;
		while (obj != null)
		{
			on_top = obj;
			obj = obj.tmp.union_find_father;
		}
		return on_top;
	}

	public IVP_BOOL grow_friction_system()
	{
		IVP_BOOL grew_new_contact_point = IVP_FALSE;

		IVP_Core start_core = this;
		int c;
		for (c = objects.len() - 1; c >= 0; c--)
		{
			IVP_Real_Object r_obj = this.objects.element_at(c);

			IVP_Synapse_Real my_synapse, next_synapse;
			for (my_synapse = r_obj.get_first_exact_synapse(); my_synapse != null; my_synapse = next_synapse)
			{
				next_synapse = my_synapse.get_next();
				IVP_Mindist my_mindist = my_synapse.get_mindist();

				if (my_mindist.mindist_function != IVP_MF_COLLISION)
				{
					continue;
				}

				IVP_DOUBLE mindist_distance;

				IVP_Core other_core = my_mindist.get_synapse(0).get_object().get_core();
				if (other_core == start_core)
				{
					other_core = my_mindist.get_synapse(1).get_object().get_core();
				}
				if (other_core.physical_unmoveable != IVP_FALSE)
				{
					if (this.physical_unmoveable != IVP_FALSE)
					{
						my_mindist.Delete();
					}
					continue;
				}

				IVP_Friction_Info_For_Core fr_info = other_core.moveable_core_has_friction_info();
				if (fr_info != null)
				{
					goto next_in_loop;
				}

				my_mindist.recalc_mindist();
				if (my_mindist.recalc_result != IVP_MDRR_OK)
				{
					continue;
				}

				mindist_distance = my_mindist.get_length();

				if (mindist_distance < ivp_mindist_settings.max_distance_for_friction)
				{
					IVP_Friction_System affected_friction_system = null;
					IVP_BOOL having_new_dist = IVP_FALSE;
					this.environment.sim_unit_mem.start_memory_transaction();
					my_mindist.try_to_generate_managed_friction(ref affected_friction_system, ref having_new_dist, this.sim_unit_of_core, IVP_TRUE);
					this.environment.sim_unit_mem.end_memory_transaction();
					if (having_new_dist == IVP_TRUE)
					{
						grew_new_contact_point = IVP_TRUE;
						other_core.reset_freeze_check_values();
					}
				}
			next_in_loop:;
			}
		}

		return grew_new_contact_point;
	}
}

public partial class IVP_Friction_Sys_Energy
{
	public virtual void do_simulation_controller(IVP_Event_Sim es, IVP_U_Vector<IVP_Core> core_list)
	{
		if ((l_friction_system.friction_dist_number <= 1) && true)
		{
			IVP_Contact_Point cp = l_friction_system.get_first_friction_dist();
			cp.recalc_friction_s_vals();
			return;
		}

		l_friction_system.fs_recalc_all_contact_points();
		if (es.sim_unit.sim_unit_just_slowed_down != IVP_FALSE)
		{
			l_friction_system.clear_integrated_anti_energy();
		}
		if (es.sim_unit.sim_unit_has_fast_objects == IVP_FALSE)
		{
			l_friction_system.remove_energy_gained_by_real_friction();
		}
	}

	public virtual void core_is_going_to_be_deleted_event(IVP_Core core)
	{
	}
}

public partial class IVP_Friction_Sys_Static
{
	private void do_simulation_single_friction(IVP_Event_Sim es)
	{

		IVP_Contact_Point cp = l_friction_system.get_first_friction_dist();

		cp.static_friction_single(es, ivp_mindist_settings.friction_dist, 1.0f);

		if ((cp.get_gap_length() >= ivp_mindist_settings.max_distance_for_friction) || (cp.get_lt().friction_is_broken == IVP_TRUE))
		{
			l_friction_system.delete_friction_distance(cp);
			return;
		}
	}

	public virtual void do_simulation_controller(IVP_Event_Sim es, IVP_U_Vector<IVP_Core> core_list)
	{
		if ((l_friction_system.friction_dist_number <= 1) && true)
		{
			do_simulation_single_friction(es);
		}
		else
		{
			l_friction_system.do_friction_system(es);
		}

		if (l_friction_system.friction_dist_number == 0)
		{
			IVP_Friction_System temp_sys = l_friction_system;
			l_friction_system = null;
			temp_sys.Delete();
			es.sim_unit.union_find_needed_for_sim_unit = IVP_TRUE;
			return;
		}
		if (l_friction_system.union_find_necessary != IVP_FALSE)
		{
			l_friction_system.union_find_necessary = IVP_FALSE;
			IVP_Core obj = l_friction_system.union_find_fr_sys();
			if (obj != null)
			{
				l_friction_system.split_friction_system(obj);
				obj.sim_unit_of_core.union_find_needed_for_sim_unit = IVP_TRUE;
			}
		}
	}

	public virtual void core_is_going_to_be_deleted_event(IVP_Core del_core)
	{
		IVP_Friction_Core_Pair my_pair;
		int j;
		for (j = l_friction_system.fr_pairs_of_objs.len() - 1; j >= 0; j--)
		{
			my_pair = l_friction_system.fr_pairs_of_objs.element_at(j);
			if ((my_pair.objs[0] == del_core) || (my_pair.objs[1] == del_core))
			{
				int k;
				for (k = my_pair.fr_dists.len() - 1; k >= 0; k--)
				{
					IVP_Contact_Point fr_mindist = my_pair.fr_dists.element_at(k);
					this.l_friction_system.delete_friction_distance(fr_mindist);
				}
			}
		}

		IVP_Friction_System fs = this.l_friction_system;
		if (fs.friction_dist_number == 0)
		{
			fs.Delete();
		}
	}
}
