
using System;
using System.Runtime.InteropServices;

namespace Liberty.Physics;

public unsafe partial class IVP_Friction_Solver
{
	public IVP_RETURN_TYPE test_gauss_solution_suggestion(IVP_DOUBLE* push_results, int* active_is_at_pos, int total_actives, IVP_U_Memory mem_friction)
	{
		int* was_already_tested = (int*)mem_friction.get_mem((uint)(dist_change_mat.columns * sizeof(int)));
		NativeMemory.Clear(was_already_tested, (nuint)(sizeof(int) * dist_change_mat.columns));

		int gauss_failed = 0;
		{
			for (int i = 0; i < total_actives; i++)
			{
				int orig_index = active_is_at_pos[i];
				IVP_Impact_Solver_Long_Term info = contact_info_vector.element_at(orig_index);

				IVP_DOUBLE push_val = push_results[i];

				IVP_DOUBLE allowed_negative = IVP_MAX_ADHESION_GAUSS * l_environment.gravity_scalar;

				if (allowed_negative > push_val * correct_x_factor * get_inv_virtual_mass(info))
				{
					gauss_failed = 1;
				}
				was_already_tested[orig_index] = (int)IVP_TRUE;
				dist_change_mat.result_vector[orig_index] = push_val;
			}
		}
		{
			for (int i = 0; i < dist_change_mat.columns; i++)
			{
				if (was_already_tested[i] == (int)IVP_FALSE)
				{
					if (dist_change_mat.matrix_check_unequation_line(i) == IVP_FAULT)
					{
						gauss_failed = 1;
						return IVP_FAULT;
					}
				}
			}
		}
		if (gauss_failed != 0)
		{
			return IVP_FAULT;
		}
		return IVP_OK;
	}

	public void factor_result_vec()
	{
		int i;
		for (i = dist_change_mat.columns - 1; i >= 0; i--)
		{
			dist_change_mat.result_vector[i] *= correct_x_factor;
		}
	}

	public void normize_constraint_equ()
	{
		IVP_DOUBLE max_val = 0.0f;
		int i;
		for (i = dist_change_mat.columns - 1; i >= 0; i--)
		{
			IVP_DOUBLE test_val = dist_change_mat.matrix_values[i * dist_change_mat.aligned_row_len + i];
			if (test_val > max_val)
			{
				max_val = test_val;
			}
		}

		IVP_DOUBLE a_norm;
		if (max_val > P_DOUBLE_EPS)
		{
			a_norm = 1.0f / max_val;
		}
		else
		{
			a_norm = 1.0f;
		}

		correct_x_factor = a_norm;

		max_val = 0.0f;
		for (i = dist_change_mat.columns - 1; i >= 0; i--)
		{
			IVP_DOUBLE test_val = IVP_Inline_Math.fabsd(dist_change_mat.desired_vector[i]);
			if (test_val > max_val)
			{
				max_val = test_val;
			}
		}

		IVP_DOUBLE b_norm;
		if (max_val > P_DOUBLE_EPS)
		{
			b_norm = 1.0f / max_val;
		}
		else
		{
			b_norm = 1.0f;
			max_val = 1.0f;
		}

		correct_x_factor *= max_val;

		for (i = 0; i < dist_change_mat.columns; i++)
		{
			IVP_DOUBLE* @base = &dist_change_mat.matrix_values[i * dist_change_mat.aligned_row_len];
			for (int j = 0; j < dist_change_mat.aligned_row_len; j++)
			{
				@base[j] *= a_norm;
			}
		}

		for (i = dist_change_mat.columns - 1; i >= 0; i--)
		{
			dist_change_mat.desired_vector[i] *= b_norm;
		}
	}

	public void solve_linear_equation_and_push(IVP_Friction_System my_fs, int* active_is_at_pos, int total_actives, IVP_U_Memory mem_friction)
	{
		int supposed_actives;
		IVP_Great_Matrix_Many_Zero actives_matrix = new IVP_Great_Matrix_Many_Zero();
		actives_matrix.columns = total_actives;
		actives_matrix.calc_aligned_row_len();

		this.normize_constraint_equ();
		actives_matrix.desired_vector = (IVP_DOUBLE*)mem_friction.get_mem((uint)(actives_matrix.aligned_row_len * sizeof(IVP_DOUBLE)));
		actives_matrix.result_vector = (IVP_DOUBLE*)mem_friction.get_mem((uint)(actives_matrix.aligned_row_len * sizeof(IVP_DOUBLE)));
		actives_matrix.matrix_values = (IVP_DOUBLE*)mem_friction.get_mem((uint)((total_actives * actives_matrix.aligned_row_len + IVP_VECFPU_SIZE - 1) * sizeof(IVP_DOUBLE)));
		actives_matrix.align_matrix_values();

		NativeMemory.Clear(dist_change_mat.result_vector, (nuint)(dist_change_mat.aligned_row_len * sizeof(IVP_DOUBLE)));

		actives_matrix.fill_from_bigger_matrix(dist_change_mat, active_is_at_pos, total_actives);

		IVP_Linear_Constraint_Solver constraint_unilateral = new IVP_Linear_Constraint_Solver();

		for (int i = 0; i < dist_change_mat.columns; i++)
		{
			dist_change_mat.matrix_values[i * dist_change_mat.aligned_row_len + i] += 1e-5f;
		}

		bool first_try = false;
		if (actives_matrix.solve_great_matrix_many_zero() == IVP_OK)
		{
			if ((test_gauss_solution_suggestion(actives_matrix.result_vector, active_is_at_pos, total_actives, mem_friction) == IVP_OK))
			{
				first_try = true;
			}
		}

		if (!first_try)
		{
			supposed_actives = my_fs.get_num_supposed_active_frdists();
			if (constraint_unilateral.init_and_solve_lc(dist_change_mat.matrix_values, dist_change_mat.desired_vector, dist_change_mat.result_vector, dist_change_mat.columns, supposed_actives, mem_friction) == IVP_OK)
			{
				first_try = true;
			}
		}
		if (first_try)
		{
			this.factor_result_vec();
			IVP_DOUBLE e_before = my_fs.kinetic_energy_of_hole_frs();
			this.do_resulting_pushes(my_fs);
			IVP_DOUBLE e_after = my_fs.kinetic_energy_of_hole_frs();
			IVP_DOUBLE e_max_grown = my_fs.get_max_energy_gain();
			if (e_after <= e_before + e_max_grown)
			{
				my_fs.confirm_complex_pushes();
				goto finish_slp;
			}
			else
			{
				my_fs.undo_complex_pushes();
			}
		}

	finish_slp:
		actives_matrix.desired_vector = null;
		actives_matrix.result_vector = null;
		actives_matrix.matrix_values = null;
	}

	public int do_resulting_pushes(IVP_Friction_System fs)
	{
		int m_index = 0;
		int active_count = 0;
		for (IVP_Contact_Point my_dist = fs.get_first_friction_dist();
			my_dist != null;
			m_index++, my_dist = fs.get_next_friction_dist(my_dist))
		{
			IVP_DOUBLE impulse_now;

			if ((m_index < fs.complex_not_necessary_number) || false)
			{
				impulse_now = 0.0f;
				goto no_complex_done;
			}

			impulse_now = dist_change_mat.result_vector[m_index];

			if (impulse_now > 0.0f)
			{
				if (my_dist.has_negative_pull_since >= 0)
				{
					my_dist.has_negative_pull_since = -1;
				}
				else
				{
					my_dist.has_negative_pull_since--;
				}
			}
			else
			{
				if (impulse_now == 0.0f)
				{
					my_dist.has_negative_pull_since = 0;
					impulse_now = my_dist.now_friction_pressure * 0.0f * this.es.delta_time;
					goto cont_for_next;
				}
				else
				{
					if (my_dist.has_negative_pull_since < 0)
					{
						my_dist.has_negative_pull_since = 0;
					}
					my_dist.has_negative_pull_since++;
					if (my_dist.has_negative_pull_since > 9)
					{
						my_dist.has_negative_pull_since = 0;
					}
				}
			}
			{
				IVP_Impact_Solver_Long_Term info = my_dist.get_lt();
				async_apply_impulse(info, impulse_now);
			}
			active_count++;

		cont_for_next:
			if (impulse_now < 0.0f)
			{
				impulse_now = 0.0f;
			}

		no_complex_done:
			my_dist.now_friction_pressure = impulse_now * this.es.i_delta_time;
		}

		return 0;
	}

	public void setup_coords_mindists(IVP_Friction_System fs)
	{
		int index_of_contact_point = 0;
		int total_dist_counter = 0;
		for (IVP_Contact_Point my_dist = fs.get_first_friction_dist();
			my_dist != null;
			my_dist = fs.get_next_friction_dist(my_dist))
		{
			IVP_Impact_Solver_Long_Term info = my_dist.tmp_contact_info;

			if (total_dist_counter < fs.complex_not_necessary_number)
			{
				info.index_in_fs = -1;
				continue;
			}
			total_dist_counter++;

			info.friction.friction_infos[0] = my_dist.get_synapse(0).get_object().get_core().get_friction_info(fs);
			info.friction.friction_infos[1] = my_dist.get_synapse(1).get_object().get_core().get_friction_info(fs);
			info.friction.dist_len = my_dist.get_gap_length();
			info.friction.has_negative_pull_since = my_dist.has_negative_pull_since;

			contact_info_vector.add(info);
			info.index_in_fs = (short)index_of_contact_point++;
		}
	}

	public void calc_distance_matrix_column(int current_contact_point_index,
		IVP_Core core, IVP_Friction_Info_For_Core fr_info,
		ref IVP_U_Float_Point rotation_vec, ref IVP_U_Float_Point translation_vec)
	{

		for (int col = 0; col < fr_info.friction_springs.n_elems; col++)
		{
			IVP_Contact_Point distance = fr_info.friction_springs.element_at(col);
			int line_num = distance.tmp_contact_info.index_in_fs;
			if (line_num < 0) continue;

			if (line_num < current_contact_point_index)
			{
			}
			int which_obj = 1;
			IVP_DOUBLE factor;

			IVP_Impact_Solver_Long_Term info = contact_info_vector.element_at(line_num);

			if (info.contact_core[0] == core)
			{
				which_obj = 0;
				factor = -1.0f;
			}
			else
			{
				factor = +1.0f;
				which_obj = 1;
			}
			if (info.contact_core[which_obj] != null)
			{
				IVP_DOUBLE speed_change_scalar = factor * get_closing_speed_core_i(info, which_obj, in rotation_vec, ref translation_vec);
				dist_change_mat.matrix_values[line_num * dist_change_mat.aligned_row_len + current_contact_point_index] += speed_change_scalar;
			}
		}
	}

	public int calc_solver_PSI(IVP_Friction_System fs, int* active_is_at_pos)
	{
		{
			int mat_width = (dist_change_mat.aligned_row_len * dist_change_mat.columns);
			for (int d = mat_width - 1; d >= 0; d--)
			{
				dist_change_mat.matrix_values[d] = 0.0f;
			}
		}

		int active_dists_so_far = 0;
		for (int i = 0; i < contact_info_vector.len(); i++)
		{
			IVP_Impact_Solver_Long_Term info = contact_info_vector.element_at(i);
			IVP_DOUBLE dist_velocity = info.get_closing_speed();

			IVP_DOUBLE distance_off = ivp_mindist_settings.friction_dist - info.friction.dist_len;
			dist_change_mat.desired_vector[i] = calc_desired_gap_speed(dist_velocity, distance_off, 1.0f);

			{
				if (info.friction.has_negative_pull_since != 0)
				{
					*active_is_at_pos = i;
					active_is_at_pos++;
					active_dists_so_far++;
				}
			}

			if (info.contact_core[0] != null)
			{
				IVP_U_Float_Point rotation_vec = default, translation_vec = default;
				test_push_core_i(info, 0, ref rotation_vec, ref translation_vec, -1.0f);
				calc_distance_matrix_column(i, info.contact_core[0], info.friction.friction_infos[0], ref rotation_vec, ref translation_vec);
			}

			if (info.contact_core[1] != null)
			{
				IVP_U_Float_Point rotation_vec = default, translation_vec = default;
				test_push_core_i(info, 1, ref rotation_vec, ref translation_vec, +1.0f);
				calc_distance_matrix_column(i, info.contact_core[1], info.friction.friction_infos[1], ref rotation_vec, ref translation_vec);
			}
		}
		int k = 0;
		for (IVP_Contact_Point my_dist = fs.get_first_friction_dist();
			my_dist != null;
			k++, my_dist = fs.get_next_friction_dist(my_dist))
		{
			if (my_dist.get_lt().index_in_fs < 0) continue;
			if (my_dist.get_lt().index_in_fs != k)
			{
				throw ivp_fatal_error();
			}
		}

		return active_dists_so_far;
	}
}

public partial class IVP_Friction_System
{
	public int get_num_supposed_active_frdists()
	{
		int sum = 0;
		IVP_Contact_Point fr_dist;
		for (fr_dist = this.get_first_friction_dist(); fr_dist != null; fr_dist = this.get_next_friction_dist(fr_dist))
		{
			if (fr_dist.has_negative_pull_since < 0)
			{
				sum++;
			}
			else
			{
				return sum;
			}
		}
		return sum;
	}

	public void reorder_mindists_for_complex()
	{
		int not_in_complex = 0;
		IVP_Contact_Point my_frdist, next_frdist;
		my_frdist = this.get_first_friction_dist();
		while (my_frdist != null)
		{
			next_frdist = this.get_next_friction_dist(my_frdist);

			if (true && ((my_frdist.get_gap_length() >= ivp_mindist_settings.max_distance_for_friction) ||
				(my_frdist.get_lt().friction_is_broken == IVP_TRUE)))
			{
				this.delete_friction_distance(my_frdist);
				my_frdist = next_frdist;
				continue;
			}

			if (my_frdist.get_gap_length() > ivp_mindist_settings.friction_dist + ivp_mindist_settings.distance_keepers_safety)
			{

				IVP_Core core0, core1;
				core0 = my_frdist.get_synapse(0).get_object().friction_core;
				core1 = my_frdist.get_synapse(1).get_object().friction_core;

				IVP_BOOL allow0 = core0.fast_piling_allowed();
				IVP_BOOL allow1 = core1.fast_piling_allowed();
				if ((((allow0) & (allow1)) | 0) != 0)
				{
					this.remove_dist_from_system(my_frdist);
					this.add_dist_to_system(my_frdist);
				}
			}

			my_frdist = next_frdist;
		}
		this.complex_not_necessary_number = (short)not_in_complex;
	}

	public void exchange_friction_dists(IVP_Contact_Point first_frd, IVP_Contact_Point second_frd)
	{
		if (this.first_friction_dist == first_frd)
		{
			this.first_friction_dist = second_frd;
		}

		{
			if (first_frd.prev_dist_in_friction != null)
			{
				first_frd.prev_dist_in_friction.next_dist_in_friction = second_frd;
			}
			if (second_frd.next_dist_in_friction != null)
			{
				second_frd.next_dist_in_friction.prev_dist_in_friction = first_frd;
			}
		}
		{
			first_frd.next_dist_in_friction = second_frd.next_dist_in_friction;
			second_frd.prev_dist_in_friction = first_frd.prev_dist_in_friction;
			first_frd.prev_dist_in_friction = second_frd;
			second_frd.next_dist_in_friction = first_frd;
		}
	}

	public void bubble_sort_dists_importance()
	{
		IVP_Contact_Point first_dist = this.get_first_friction_dist();
		IVP_Contact_Point second_dist;
		if (first_dist == null)
		{
			return;
		}
		while (true)
		{
			second_dist = get_next_friction_dist(first_dist);
			if (second_dist == null)
			{
				break;
			}
			if (first_dist.has_negative_pull_since > second_dist.has_negative_pull_since)
			{
				exchange_friction_dists(first_dist, second_dist);
				IVP_Contact_Point test_dist;
				while ((test_dist = get_prev_friction_dist(second_dist)) != null && (test_dist.has_negative_pull_since > second_dist.has_negative_pull_since))
				{
					exchange_friction_dists(test_dist, second_dist);
				}
				second_dist = first_dist;
			}
			first_dist = second_dist;
		}
	}

	public IVP_BOOL core_is_terminal_in_fs(IVP_Core test_core)
	{
		int total_number_of_partners = 0;
		for (int i = fr_pairs_of_objs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair fcp = fr_pairs_of_objs.element_at(i);
			if ((fcp.objs[0] == test_core) || (fcp.objs[1] == test_core))
			{
				int unmov = (int)(fcp.objs[0].physical_unmoveable | fcp.objs[1].physical_unmoveable);
				if (unmov == 0)
				{
					total_number_of_partners++;
				}
			}
		}
		if (total_number_of_partners > 1) return IVP_FALSE;
		return IVP_TRUE;
	}

	public void static_fr_oversized_matrix_panic()
	{
		IVP_Core my_core;
		int i;
		for (i = moveable_cores_of_friction_system.len() - 1; i >= 0; i--)
		{
			my_core = moveable_cores_of_friction_system.element_at(i);
			my_core.fast_piling_allowed_flag = IVP_TRUE;
			if (this.core_is_terminal_in_fs(my_core) != IVP_FALSE)
			{
			}
			else
			{
				my_core.speed.set_to_zero();
				my_core.rot_speed.set_to_zero();
			}
		}
	}

	public unsafe void do_friction_system(IVP_Event_Sim es_in)
	{
		IVP_U_Memory my_mem = l_environment.short_term_mem;
		my_mem.start_memory_transaction();

		friction_global_counter++;

		this.bubble_sort_dists_importance();
		this.reorder_mindists_for_complex();

		if ((this.friction_dist_number - this.complex_not_necessary_number) > IVP_MAX_FRICTION_MATRIX)
		{
			this.static_fr_oversized_matrix_panic();
			my_mem.end_memory_transaction();
			return;
		}

		IVP_Friction_Solver fr_solver = new IVP_Friction_Solver(this, es_in);

		fr_solver.setup_coords_mindists(this);
		int* original_pos_of_active = (int*)my_mem.get_mem((uint)(friction_dist_number * sizeof(int)));

		while (true)
		{
			int num_actives = fr_solver.calc_solver_PSI(this, original_pos_of_active);

			fr_solver.solve_linear_equation_and_push(this, original_pos_of_active, num_actives, my_mem);
			break;
		}
		my_mem.end_memory_transaction();
	}

	public IVP_FLOAT kinetic_energy_of_hole_frs()
	{
		IVP_DOUBLE sum = 0.0f;
		for (int i = cores_of_friction_system.len() - 1; i >= 0; i--)
		{
			IVP_Core my_obj = cores_of_friction_system.element_at(i);
			IVP_U_Float_Point speed_vec = default, rot_vec = default;
			speed_vec.add(in my_obj.speed, in my_obj.speed_change);
			rot_vec.add(in my_obj.rot_speed, in my_obj.rot_speed_change);
			sum += my_obj.get_energy_on_test(in speed_vec, in rot_vec);
		}
		return sum;
	}

	public void confirm_complex_pushes()
	{
		for (int k = moveable_cores_of_friction_system.len() - 1; k >= 0; k--)
		{
			IVP_Core my_core = moveable_cores_of_friction_system.element_at(k);
			my_core.commit_all_async_pushes();
		}
	}

	public void undo_complex_pushes()
	{
		for (int k = moveable_cores_of_friction_system.len() - 1; k >= 0; k--)
		{
			IVP_Core my_core = moveable_cores_of_friction_system.element_at(k);
			my_core.abort_all_async_pushes();
		}
	}

	public IVP_FLOAT get_max_energy_gain()
	{
		IVP_DOUBLE sum_gain = 0.0f;
		for (int k = cores_of_friction_system.len() - 1; k >= 0; k--)
		{
			IVP_Core my_core = cores_of_friction_system.element_at(k);
			if (my_core.physical_unmoveable == IVP_FALSE)
			{
				IVP_DOUBLE force_gravity = my_core.get_mass() * 9.81f;
				sum_gain += force_gravity * 0.1f;
			}
		}
		return sum_gain;
	}
}
