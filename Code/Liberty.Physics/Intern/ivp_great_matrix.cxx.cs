
using static Liberty.Physics.ivp_great_matrix_cxx;

namespace Liberty.Physics;

internal static class ivp_great_matrix_cxx
{
	public const int IVP_UNILATERAL_SOLVER_MAX_STEP = 250;
	public const float IVP_STATIC_FRICTION_TEST_EPS = 0.00001f;
	public const int IVP_NUMERIC_TEST_EVERY_N = 7;
}

public static class IVP_VecFPU
{
	public static void fpu_add_multiple_row(IVP_DOUBLE[] target, int target_index, IVP_DOUBLE[] source, int source_index, IVP_DOUBLE factor, int size, bool adress_aligned)
	{
		if (!adress_aligned)
		{
			int aligned_source_index = source_index & ~(IVP_VECFPU_SIZE - 1);
			target_index &= ~(IVP_VECFPU_SIZE - 1);
			size += source_index - aligned_source_index;
			source_index = aligned_source_index;
		}

		for (int i = size; i > 0; i -= IVP_VECFPU_SIZE)
		{
			IVP_DOUBLE a = source[source_index + 0] * factor;
			IVP_DOUBLE b = source[source_index + 1] * factor;
			IVP_DOUBLE c = source[source_index + 2] * factor;
			IVP_DOUBLE d = source[source_index + 3] * factor;
			a += target[target_index + 0];
			b += target[target_index + 1];
			c += target[target_index + 2];
			d += target[target_index + 3];
			target[target_index + 0] = a;
			target[target_index + 1] = b;
			target[target_index + 2] = c;
			target[target_index + 3] = d;
			target_index += IVP_VECFPU_SIZE;
			source_index += IVP_VECFPU_SIZE;
		}
	}

	public static IVP_DOUBLE fpu_large_dot_product(IVP_DOUBLE[] a, int a_index, IVP_DOUBLE[] b, int b_index, int size, bool adress_aligned)
	{
		if (!adress_aligned)
		{
			int aligned_a_index = a_index & ~(IVP_VECFPU_SIZE - 1);
			b_index &= ~(IVP_VECFPU_SIZE - 1);
			size += a_index - aligned_a_index;
			a_index = aligned_a_index;
		}
		IVP_DOUBLE sum = 0.0f;
		for (int i = size - 1; i >= 0; i--)
		{
			sum += a[a_index + i] * b[b_index + i];
		}
		return sum;
	}

	public static void fpu_multiply_row(IVP_DOUBLE[] target, int target_index, IVP_DOUBLE factor, int size, bool adress_aligned)
	{
		if (!adress_aligned)
		{
			int aligned_index = target_index & ~(IVP_VECFPU_SIZE - 1);
			size += target_index - aligned_index;
			target_index = aligned_index;
		}
		for (int i = size; i > 0; i -= IVP_VECFPU_SIZE)
		{
			IVP_DOUBLE a = target[target_index + 0] * factor;
			IVP_DOUBLE b = target[target_index + 1] * factor;
			IVP_DOUBLE c = target[target_index + 2] * factor;
			IVP_DOUBLE d = target[target_index + 3] * factor;
			target[target_index + 0] = a;
			target[target_index + 1] = b;
			target[target_index + 2] = c;
			target[target_index + 3] = d;
			target_index += IVP_VECFPU_SIZE;
		}
	}

	public static void fpu_exchange_rows(IVP_DOUBLE[] target1, int target1_index, IVP_DOUBLE[] target2, int target2_index, int size, bool adress_aligned)
	{
		if (!adress_aligned)
		{
			int aligned_index = target1_index & ~(IVP_VECFPU_SIZE - 1);
			size += target1_index - aligned_index;
			target1_index = aligned_index;
			target2_index &= ~(IVP_VECFPU_SIZE - 1);
		}
		for (int i = size; i > 0; i -= IVP_VECFPU_SIZE)
		{
			for (int j = 0; j < IVP_VECFPU_SIZE; j++)
			{
				IVP_DOUBLE h = target1[target1_index + j];
				target1[target1_index + j] = target2[target2_index + j];
				target2[target2_index + j] = h;
			}
			target1_index += IVP_VECFPU_SIZE;
			target2_index += IVP_VECFPU_SIZE;
		}
	}

	public static void fpu_copy_rows(IVP_DOUBLE[] target, int target_index, IVP_DOUBLE[] source, int source_index, int size, bool adress_aligned)
	{
		if (!adress_aligned)
		{
			int aligned_source_index = source_index & ~(IVP_VECFPU_SIZE - 1);
			size += source_index - aligned_source_index;
			source_index = aligned_source_index;
			target_index &= ~(IVP_VECFPU_SIZE - 1);
		}
		for (int i = size - 1; i >= 0; i -= IVP_VECFPU_SIZE)
		{
			for (int j = 0; j < IVP_VECFPU_SIZE; j++)
			{
				target[target_index + j] = source[source_index + j];
			}
			target_index += IVP_VECFPU_SIZE;
			source_index += IVP_VECFPU_SIZE;
		}
	}

	public static void fpu_set_row_to_zero(IVP_DOUBLE[] target, int target_index, int size, bool adress_aligned)
	{
		if (!adress_aligned)
		{
			int aligned_index = target_index & ~(IVP_VECFPU_SIZE - 1);
			size += target_index - aligned_index;
			target_index = aligned_index;
		}
		for (int i = size - 1; i >= 0; i -= IVP_VECFPU_SIZE)
		{
			for (int j = 0; j < IVP_VECFPU_SIZE; j++)
			{
				target[target_index + j] = 0.0f;
			}
			target_index += IVP_VECFPU_SIZE;
		}
	}
}

public partial class IVP_Great_Matrix_Many_Zero
{
	public IVP_RETURN_TYPE matrix_check_unequation_line(int linenum)
	{
		int dline = aligned_row_len * linenum;
		IVP_DOUBLE left_side = 0.0f;
		for (int i = 0; i < columns; i++)
		{
			left_side += result_vector[i] * matrix_values[dline++];
		}
		IVP_DOUBLE eps = IVP_Inline_Math.fabsd(desired_vector[linenum] * IVP_STATIC_FRICTION_TEST_EPS);
		if (left_side + eps >= desired_vector[linenum])
		{
			return IVP_OK;
		}
		else
		{
			return IVP_FAULT;
		}
	}

	public void add_multiple_line(int first, int second, IVP_DOUBLE factor)
	{
		int first_line = first * this.aligned_row_len + first;
		int second_line = second * this.aligned_row_len + first;

		IVP_VecFPU.fpu_add_multiple_row(matrix_values, second_line, matrix_values, first_line, factor, columns - first, false);
		desired_vector[second] += desired_vector[first] * factor;
	}

	public IVP_RETURN_TYPE solve_great_matrix_many_zero()
	{
		transform_to_lower_null_triangle();
		IVP_RETURN_TYPE rt = solve_lower_null_matrix();
		return rt;
	}

	public void find_pivot_in_column(int col)
	{
		IVP_DOUBLE best_val = IVP_Inline_Math.fabsd(matrix_values[col * aligned_row_len + col]);
		int pos = -1;
		for (int i = columns - 1; i > col; i--)
		{
			IVP_DOUBLE h = matrix_values[i * aligned_row_len + col];
			if (IVP_Inline_Math.fabsd(h) > best_val)
			{
				best_val = IVP_Inline_Math.fabsd(h);
				pos = i;
			}
		}
		if (pos >= 0)
		{
			exchange_rows(col, pos);
		}
	}

	public void exchange_rows(int a, int b)
	{
		IVP_DOUBLE h;
		IVP_VecFPU.fpu_exchange_rows(matrix_values, b * aligned_row_len, matrix_values, a * aligned_row_len, columns, true);

		h = desired_vector[a];
		desired_vector[a] = desired_vector[b];
		desired_vector[b] = h;
	}

	public void transform_to_lower_null_triangle()
	{
		int i, j;

		for (j = 0; j < columns; j++)
		{
			IVP_DOUBLE diagonal_elem, negativ_inv_diagonal;
			find_pivot_in_column(j);
			diagonal_elem = matrix_values[j * aligned_row_len + j];
			if (IVP_Inline_Math.fabsd(diagonal_elem) < MATRIX_EPS)
			{
				continue;
			}

			negativ_inv_diagonal = -1.0f / diagonal_elem;
			for (i = j + 1; i < columns; i++)
			{
				IVP_DOUBLE col_down_elem = matrix_values[i * aligned_row_len + j];
				if (IVP_Inline_Math.fabsd(col_down_elem) > MATRIX_EPS)
				{
					add_multiple_line(j, i, col_down_elem * negativ_inv_diagonal);
				}
			}
		}

	}

	public IVP_RETURN_TYPE solve_lower_null_matrix()
	{
		int i;
		for (i = columns - 1; i >= 0; i--)
		{
			int pointer_in_line = i * aligned_row_len + columns - 1;

			IVP_DOUBLE right_side = desired_vector[i];
			for (int j = columns - 1; j > i; j--)
			{
				right_side -= desired_vector[j] * matrix_values[pointer_in_line];
				pointer_in_line--;
			}
			IVP_DOUBLE left_side = matrix_values[pointer_in_line];
			if (IVP_Inline_Math.fabsd(left_side) < MATRIX_EPS)
			{
				if (IVP_Inline_Math.fabsd(right_side) < MATRIX_EPS * 1000.0f)
				{
					desired_vector[i] = 0.0f;
				}
				else
				{
					if (true)
					{
						i = columns - 1;
						while (i >= 0)
						{
							result_vector[i] = 0.0f;
							i--;
						}
					}
					return IVP_FAULT;
				}
			}
			else
			{
				desired_vector[i] = right_side / left_side;
			}
		}

		for (i = 0; i < columns; i++)
		{
			result_vector[i] = desired_vector[i];
		}

		return IVP_OK;
	}

	public IVP_Great_Matrix_Many_Zero()
	{
		MATRIX_EPS = 1.0f / 10E8f;
		matrix_values = null;
		desired_vector = null;
		result_vector = null;
		columns = 0;
	}

	public void fill_from_bigger_matrix(IVP_Great_Matrix_Many_Zero big_matrix, int[] original_pos, int n_column)
	{
		if (n_column == 0) return;
		if (original_pos[n_column - 1] == n_column - 1)
		{
			for (int i = 0; i < n_column; i++)
			{
				int source = original_pos[i] * big_matrix.aligned_row_len;
				int dest = i * aligned_row_len;
				IVP_VecFPU.fpu_copy_rows(matrix_values, dest, big_matrix.matrix_values, source, aligned_row_len, true);
				this.desired_vector[i] = big_matrix.desired_vector[original_pos[i]];
			}
		}
		else
		{
			for (int i = 0; i < n_column; i++)
			{
				int dest = i * aligned_row_len;

				int source = original_pos[i] * big_matrix.aligned_row_len;
				for (int j = 0; j < n_column; j++)
				{
					matrix_values[dest + j] = big_matrix.matrix_values[source + original_pos[j]];
				}
				this.desired_vector[i] = big_matrix.desired_vector[original_pos[i]];
			}
		}
	}

	public void mult_aligned()
	{

		int j;
		for (j = 0; j < columns; j++)
		{
			int i;
			IVP_DOUBLE left_side = 0.0f;
			int source = j * aligned_row_len;
			for (i = 0; i < columns; i++)
			{
				left_side += matrix_values[source + i] * desired_vector[i];
			}
			result_vector[j] = left_side;
		}
	}
}

public partial class IVP_Linear_Constraint_Solver
{
	private void mult_active_x_for_accel()
	{
		int i, j;
		for (i = r_actives; i < n_variables; i++)
		{
			IVP_DOUBLE sum = 0.0f;
			int row_of_A = actives_inactives_ignored[i];
			IVP_DOUBLE[] row_vals = full_solver_mat.matrix_values;
			int row = row_of_A * aligned_size;
			int real_pos;
			for (j = 0; j < r_actives; j++)
			{
				real_pos = actives_inactives_ignored[j];
				sum += delta_f[real_pos] * row_vals[row + real_pos];
			}
			real_pos = actives_inactives_ignored[ignored_pos];
			sum += row_vals[row + real_pos] * 1.0f;
			delta_accel[row_of_A] = sum;
		}
	}

	private void mult_x_with_full_A_minus_b()
	{
		for (int i = 0; i < n_variables; i++)
		{
			IVP_DOUBLE sum = IVP_VecFPU.fpu_large_dot_product(full_A, i * aligned_size, full_x, 0, n_variables, true);
			temp[i] = sum - full_b[i];
		}
	}

	private bool numerical_stability_ok()
	{
		mult_x_with_full_A_minus_b();
		int k;
		IVP_DOUBLE val;
		for (k = 0; k < r_actives; k++)
		{
			val = IVP_Inline_Math.fabsd(temp[actives_inactives_ignored[k]]);
			if (val > TEST_EPS)
			{
				return false;
			}
		}
		for (k = r_actives; k < n_variables; k++)
		{
			val = IVP_Inline_Math.fabsd(temp[actives_inactives_ignored[k]] - accel[actives_inactives_ignored[k]]);
			if (val > TEST_EPS)
			{
				return false;
			}
		}
		return true;
	}

	private void alloc_memory()
	{
		actives_inactives_ignored = new int[aligned_size];

		accel = new IVP_DOUBLE[aligned_size];
		delta_accel = new IVP_DOUBLE[aligned_size];
		delta_f = new IVP_DOUBLE[aligned_size];
		reset_x = new IVP_DOUBLE[aligned_size];
		reset_accel = new IVP_DOUBLE[aligned_size];

		lu_sub_solver.L_matrix = new IVP_DOUBLE[aligned_size * n_variables];
		lu_sub_solver.U_matrix = new IVP_DOUBLE[aligned_size * n_variables];
		lu_sub_solver.input_vec = new IVP_DOUBLE[aligned_size];
		lu_sub_solver.out_vec = new IVP_DOUBLE[aligned_size];
		lu_sub_solver.temp_vec = new IVP_DOUBLE[aligned_size];
		lu_sub_solver.mult_vec = new IVP_DOUBLE[aligned_size];

		sub_solver_mat.matrix_values = new IVP_DOUBLE[aligned_size * n_variables];
		sub_solver_mat.desired_vector = new IVP_DOUBLE[aligned_size];
		sub_solver_mat.result_vector = new IVP_DOUBLE[aligned_size];

		inv_mat.matrix_values = new IVP_DOUBLE[aligned_size * n_variables];
		inv_mat.desired_vector = new IVP_DOUBLE[aligned_size];
		inv_mat.result_vector = new IVP_DOUBLE[aligned_size];
	}

	public IVP_RETURN_TYPE init_and_solve_lc(IVP_DOUBLE[] A_in, IVP_DOUBLE[] b_in, IVP_DOUBLE[] result_vec_out, int var_num, int actives_at_begin)
	{
		n_variables = var_num;
		aligned_size = (int)((uint)(n_variables + IVP_VECFPU_SIZE - 1) & IVP_VECFPU_MASK);

		alloc_memory();

		r_actives = 0;
		ignored_pos = 0;
		SOLVER_EPS = 1E-7f;
		GAUSS_EPS = SOLVER_EPS;
		TEST_EPS = SOLVER_EPS * 1000.0f;
		sub_solver_status = 0;
		MAX_STEP_LEN = 10000;

		lu_sub_solver.aligned_row_len = aligned_size;
		lu_sub_solver.n_sub = 0;
		lu_sub_solver.MATRIX_EPS = SOLVER_EPS * 10;

		temp = lu_sub_solver.temp_vec;

		sub_solver_mat.MATRIX_EPS = GAUSS_EPS;

		inv_mat.MATRIX_EPS = SOLVER_EPS;

		full_solver_mat.columns = var_num;
		full_solver_mat.aligned_row_len = aligned_size;
		full_solver_mat.matrix_values = A_in;
		full_solver_mat.desired_vector = delta_f;
		full_solver_mat.result_vector = delta_accel;
		full_solver_mat.MATRIX_EPS = SOLVER_EPS;

		int i;
		for (i = 0; i < aligned_size; i++)
		{
			actives_inactives_ignored[i] = i;
			result_vec_out[i] = 0.0f;
			accel[i] = -b_in[i];
		}

		full_A = A_in;
		full_b = b_in;
		full_x = result_vec_out;

		first_permute_index = 0;
		second_permute_index = 0;
		first_permute_ignored = 0;
		second_permute_ignored = 0;


		startup_setup(actives_at_begin);
		IVP_RETURN_TYPE ret_val = solve_lc();

		full_solver_mat.result_vector = null;
		full_solver_mat.desired_vector = null;
		full_solver_mat.matrix_values = null;
		sub_solver_mat.result_vector = null;
		sub_solver_mat.desired_vector = null;
		sub_solver_mat.matrix_values = null;
		inv_mat.result_vector = null;
		inv_mat.desired_vector = null;
		inv_mat.matrix_values = null;

		return ret_val;
	}

	private void decrement_sub_solver(int sub_pos)
	{
		if (sub_solver_status == 0)
		{
			if (lu_sub_solver.decrement_l_u(sub_pos) != IVP_OK)
			{
				sub_solver_status = 2;
			}
		}
		else
		{
			lu_sub_solver.n_sub--;
		}
	}

	private void increment_sub_solver()
	{
		int k;
		int new_var_orig = actives_inactives_ignored[r_actives - 1];
		if (sub_solver_status == 0)
		{
			for (k = 0; k < r_actives; k++)
			{
				lu_sub_solver.U_matrix[lu_sub_solver.n_sub * lu_sub_solver.aligned_row_len + k] = full_A[new_var_orig * aligned_size + actives_inactives_ignored[k]];
			}
			for (k = 0; k < r_actives - 1; k++)
			{
				lu_sub_solver.input_vec[k] = full_A[aligned_size * actives_inactives_ignored[k] + new_var_orig];
			}
			if (lu_sub_solver.increment_l_u() != IVP_OK)
			{
				sub_solver_status = 2;
			}
		}
		else
		{
			lu_sub_solver.n_sub++;
		}
	}

	private void do_a_little_random_permutation()
	{

		if (r_actives < 2)
		{
			return;
		}

		first_permute_index += 1;
		second_permute_index += 2;

		while (first_permute_index >= r_actives)
		{
			first_permute_index -= r_actives;
		}
		while (second_permute_index >= r_actives)
		{
			second_permute_index -= r_actives;
		}
		exchange_lcs_variables(first_permute_index, second_permute_index);

		first_permute_ignored += 1;
		second_permute_ignored += 2;

		int free_space = n_variables - ignored_pos - 1;
		if (free_space < 2)
		{
			return;
		}
		while (first_permute_ignored >= free_space)
		{
			first_permute_ignored -= free_space;
		}
		while (second_permute_ignored >= free_space)
		{
			second_permute_ignored -= free_space;
		}
		exchange_lcs_variables(first_permute_ignored + ignored_pos + 1, second_permute_ignored + ignored_pos + 1);
	}

	private void move_not_necessary_actives_to_inactives()
	{
		int i;
		for (i = 0; i < r_actives; i++)
		{
			if (full_x[actives_inactives_ignored[i]] < SOLVER_EPS)
			{
				full_x[actives_inactives_ignored[i]] = 0.0f;
				exchange_lcs_variables(i, r_actives - 1);
				r_actives--;
				decrement_sub_solver(i);
				i--;
			}
		}
	}

	private void increase_step_count(ref int step_count)
	{
		(step_count)++;
	}

	private enum lcs_step
	{
		perform_full_setup,
		stability_tested,
		move_ignored_to_active,
		move_ignored_to_inactive,
		next_step,
	}

	private IVP_RETURN_TYPE solve_lc()
	{
		int index;
		int step_count = 0;
		int nr_zero_steps = 0;
		bool did_real_step = false;
		int next_numeric_stability_test = IVP_NUMERIC_TEST_EVERY_N;

		IVP_DOUBLE solver_eps = SOLVER_EPS;

		while (true)
		{
			if (did_real_step)
			{
				increase_step_count(ref step_count);
			}
			if (step_count > IVP_UNILATERAL_SOLVER_MAX_STEP)
			{
				return IVP_FAULT;
			}
			int limiting_var = 0;

			lcs_step step;
			if (next_numeric_stability_test == 0)
			{
				if ((!numerical_stability_ok()))
				{
					step = lcs_step.perform_full_setup;
				}
				else
				{
					next_numeric_stability_test = IVP_NUMERIC_TEST_EVERY_N;
					step = lcs_step.stability_tested;
				}
			}
			else
			{
				next_numeric_stability_test--;
				step = lcs_step.stability_tested;
			}

			while (step == lcs_step.perform_full_setup || step == lcs_step.stability_tested)
			{
				if (step == lcs_step.perform_full_setup)
				{
					increase_step_count(ref step_count);
					if (step_count > IVP_UNILATERAL_SOLVER_MAX_STEP)
					{
						return IVP_FAULT;
					}
					nr_zero_steps = 0;
					if (full_setup() == IVP_FAULT)
					{
						return IVP_FAULT;
					}
					next_numeric_stability_test = IVP_NUMERIC_TEST_EVERY_N;
				}

				if (ignored_pos >= n_variables)
				{
					return IVP_OK;
				}

				int ignored_full_index = actives_inactives_ignored[ignored_pos];

				if ((sub_solver_status > 0))
				{
					if ((sub_solver_status == 1) && did_real_step)
					{
						do_a_little_random_permutation();
						if (setup_l_u_solver() == IVP_OK)
						{
							sub_solver_status = 0;
						}
					}
					else
					{
						sub_solver_status = 1;
					}
				}

				if (IVP_Inline_Math.fabsd(accel[ignored_full_index]) < solver_eps)
				{
					limiting_var = ignored_pos;
					if (IVP_Inline_Math.fabsd(full_x[ignored_full_index]) < solver_eps)
					{
						step = lcs_step.move_ignored_to_inactive;
					}
					else
					{
						step = lcs_step.move_ignored_to_active;
					}
					continue;
				}

				if (accel[ignored_full_index] < 0.0f)
				{
					IVP_DOUBLE smallest_step;

					if (get_fdirection() == IVP_FAULT)
					{
						step = lcs_step.perform_full_setup;
						continue;
					}
					delta_f[ignored_full_index] = 1.0f;

					mult_active_x_for_accel();

					int i;
					for (i = 0; i < r_actives; i++)
					{
						int index_full = actives_inactives_ignored[i];
						delta_accel[index_full] = 0.0f;
					}

					if (-accel[ignored_full_index] < delta_accel[ignored_full_index] * MAX_STEP_LEN)
					{
						smallest_step = -accel[ignored_full_index] / delta_accel[ignored_full_index];
						limiting_var = ignored_pos;
					}
					else
					{
						limiting_var = -1;
						smallest_step = P_DOUBLE_MAX;
					}

					bool limiting_var_found = false;
					for (i = 0; i < r_actives; i++)
					{
						index = actives_inactives_ignored[i];
						IVP_DOUBLE del_f = delta_f[index];
						if (del_f < -solver_eps)
						{
							IVP_DOUBLE local_step = -full_x[index] / del_f;
							if ((IVP_Inline_Math.fabsd(local_step) < solver_eps) && (full_x[index] < solver_eps))
							{
								limiting_var = i;
								smallest_step = local_step;
								limiting_var_found = true;
								break;
							}
							if (local_step < smallest_step + solver_eps)
							{
								smallest_step = local_step;
								limiting_var = i;
							}
						}
					}

					if (!limiting_var_found)
					{
						for (i = r_actives; i < ignored_pos; i++)
						{
							index = actives_inactives_ignored[i];
							IVP_DOUBLE del_a = delta_accel[index];
							if (del_a < -SOLVER_EPS)
							{
								IVP_DOUBLE local_step = -accel[index] / del_a;
								if (local_step < smallest_step - solver_eps)
								{
									if ((IVP_Inline_Math.fabsd(local_step) > solver_eps) || (limiting_var == ignored_pos) || true)
									{
										smallest_step = local_step;
										limiting_var = i;
									}
								}
							}
						}

						if (smallest_step < 0.0f)
						{
							smallest_step = 0.0f;
						}

						if (limiting_var < 0)
						{
							return IVP_FAULT;
						}
					}

					if (smallest_step > MAX_STEP_LEN)
					{
						step = lcs_step.perform_full_setup;
						continue;
					}
					if (smallest_step < SOLVER_EPS)
					{
						nr_zero_steps++;
						if (nr_zero_steps > (n_variables >> 1) + 2)
						{
							step = lcs_step.perform_full_setup;
							continue;
						}
					}
					else
					{
						nr_zero_steps = 0;
					}
					did_real_step = true;
					update_step_vars(smallest_step);

					if (limiting_var < r_actives)
					{

						int indx = actives_inactives_ignored[limiting_var];
						full_x[indx] = 0.0f;
						r_actives--;
						exchange_lcs_variables(r_actives, limiting_var);
						decrement_sub_solver(limiting_var);
						step = lcs_step.next_step;
						continue;
					}
					if (limiting_var < ignored_pos)
					{
						if (smallest_step > SOLVER_EPS)
						{
							move_not_necessary_actives_to_inactives();
						}

						int indx = actives_inactives_ignored[limiting_var];
						accel[indx] = 0.0f;
						exchange_lcs_variables(r_actives, limiting_var);
						r_actives++;
						increment_sub_solver();
						step = lcs_step.next_step;
						continue;
					}
					step = lcs_step.move_ignored_to_active;
					continue;
				}
				step = lcs_step.move_ignored_to_inactive;
			}

			if (step == lcs_step.move_ignored_to_active)
			{
				move_not_necessary_actives_to_inactives();
				int indx = actives_inactives_ignored[limiting_var];
				accel[indx] = 0.0f;
				if (full_x[indx] < 0.0f)
				{
					full_x[indx] = 0.0f;
				}
				exchange_lcs_variables(r_actives, limiting_var);
				ignored_pos++;
				r_actives++;
				if (ignored_pos < n_variables)
				{
					increment_sub_solver();
				}
				else
				{
					next_numeric_stability_test = 0;
				}
			}
			else if (step == lcs_step.move_ignored_to_inactive)
			{
				did_real_step = false;
				int indx = actives_inactives_ignored[ignored_pos];

				full_x[indx] = 0.0f;
				if (accel[indx] < 0.0f)
				{
					accel[indx] = 0.0f;
				}
				ignored_pos++;
				if (ignored_pos >= n_variables)
				{
					next_numeric_stability_test = 0;
				}
			}
		}
	}

	private void exchange_lcs_variables(int first_nr, int second_nr)
	{
		int full_space_0, full_space_1;
		full_space_0 = actives_inactives_ignored[second_nr];
		full_space_1 = actives_inactives_ignored[first_nr];
		actives_inactives_ignored[first_nr] = full_space_0;
		actives_inactives_ignored[second_nr] = full_space_1;
	}

	private void update_step_vars(IVP_DOUBLE step_size)
	{
		int i;
		for (i = 0; i < n_variables; i++)
		{
			accel[i] = accel[i] + step_size * delta_accel[i];
			full_x[i] = full_x[i] + step_size * delta_f[i];
		}

		for (i = r_actives; i < ignored_pos; i++)
		{
			if (accel[actives_inactives_ignored[i]] < 0.0f)
			{
				accel[actives_inactives_ignored[i]] = 0.0f;
			}
		}
		for (i = 0; i < r_actives; i++)
		{
			if (full_x[actives_inactives_ignored[i]] < 0.0f)
			{
				full_x[actives_inactives_ignored[i]] = 0.0f;
			}
		}
	}

	private IVP_RETURN_TYPE get_fdirection()
	{
		int i, k;
		for (i = 0; i < aligned_size; i++)
		{
			this.delta_f[i] = 0.0f;
		}

		if (r_actives == 0)
		{
			return IVP_OK;
		}

		IVP_RETURN_TYPE ret_val = IVP_FAULT;

		if (sub_solver_status == 0)
		{
			int ignored_index = actives_inactives_ignored[ignored_pos];

			for (k = 0; k < r_actives; k++)
			{
				int index = actives_inactives_ignored[k];
				lu_sub_solver.input_vec[k] = -this.full_A[index * aligned_size + ignored_index];
			}
			lu_sub_solver.solve_lin_equ();
			ret_val = IVP_OK;
		}
		else
		{
			sub_solver_mat.columns = r_actives;
			sub_solver_mat.calc_aligned_row_len();
			int ignored_index = actives_inactives_ignored[ignored_pos];

			for (i = 0; i < r_actives; i++)
			{
				int index = actives_inactives_ignored[i];
				sub_solver_mat.desired_vector[i] = -this.full_A[index * aligned_size + ignored_index];

				int j;
				for (j = 0; j < r_actives; j++)
				{
					int index2 = actives_inactives_ignored[j];
					sub_solver_mat.matrix_values[i * sub_solver_mat.aligned_row_len + j] = this.full_A[index * aligned_size + index2];
				}
			}
			ret_val = sub_solver_mat.solve_great_matrix_many_zero();
			for (i = 0; i < r_actives; i++)
			{
				lu_sub_solver.out_vec[i] = sub_solver_mat.result_vector[i];
			}
		}

		for (i = 0; i < r_actives; i++)
		{
			this.delta_f[actives_inactives_ignored[i]] = lu_sub_solver.out_vec[i];
		}

		this.delta_f[actives_inactives_ignored[ignored_pos]] = 1.0f;

		return ret_val;
	}

	private IVP_RETURN_TYPE setup_l_u_solver()
	{
		int i;
		for (i = 0; i < r_actives; i++)
		{
			int index = actives_inactives_ignored[i];
			lu_sub_solver.input_vec[i] = full_b[index];
			int source = index * aligned_size;
			int dest = i * lu_sub_solver.aligned_row_len;
			for (int j = 0; j < r_actives; j++)
			{
				int index2 = actives_inactives_ignored[j];
				lu_sub_solver.U_matrix[dest + j] = this.full_A[source + index2];
			}
		}

		return lu_sub_solver.l_u_decomposition_with_pivoting();
	}

	private void lcs_bubble_sort_x_vals()
	{
		int r1 = 0;
		int r2;
		while (true)
		{
			r2 = r1 + 1;
			if (r2 >= r_actives)
			{
				break;
			}
			if (full_x[actives_inactives_ignored[r1]] < full_x[actives_inactives_ignored[r2]])
			{
				exchange_lcs_variables(r1, r2);
				int r_t = r1;
				while ((r_t > 0) && (full_x[actives_inactives_ignored[r_t - 1]] < full_x[actives_inactives_ignored[r_t]]))
				{
					exchange_lcs_variables(r_t, r_t - 1);
					r_t--;
				}
			}
			r1 = r2;
		}
	}

	private void get_values_when_setup()
	{
		full_solver_mat.result_vector = reset_accel;
		full_solver_mat.desired_vector = reset_x;
		full_solver_mat.mult_aligned();
		full_solver_mat.result_vector = delta_accel;
		full_solver_mat.desired_vector = delta_f;

		int i;
		{
			for (i = 0; i < n_variables; i++)
			{
				reset_accel[i] -= full_b[i];
			}
		}

		for (i = 0; i < r_actives; i++)
		{
			reset_accel[actives_inactives_ignored[i]] = 0.0f;
		}

		for (i = n_variables - 1; i >= 0; i--)
		{
			accel[i] = reset_accel[i];
			full_x[i] = reset_x[i];
		}
	}

	private void startup_setup(int try_actives)
	{
		r_actives = try_actives;
		ignored_pos = try_actives;
		lu_sub_solver.n_sub = r_actives;

		int i;
		for (i = 0; i < aligned_size; i++)
		{
			reset_x[i] = 0.0f;
		}
		if (setup_l_u_solver() == IVP_OK)
		{
			sub_solver_status = 0;

			bool fast_setup_failed = false;
			bool begin_of_while = true;
			while (begin_of_while)
			{
				begin_of_while = false;
				lu_sub_solver.solve_lin_equ();
				for (i = 0; i < r_actives; i++)
				{
					int index = actives_inactives_ignored[i];
					reset_x[index] = lu_sub_solver.out_vec[i];
				}
				get_values_when_setup();

				for (i = r_actives - 1; i >= 0; i--)
				{
					int index = actives_inactives_ignored[i];
					if (full_x[index] < 0.0f)
					{
						full_x[index] = 0.0f;
						reset_x[index] = 0.0f;
						r_actives--;
						ignored_pos--;
						exchange_lcs_variables(r_actives, i);
						decrement_sub_solver(i);
						if (sub_solver_status > 0)
						{
							for (i = 0; i < n_variables; i++)
							{
								accel[i] = 0.0f;
								full_x[i] = 0.0f;
							}
							fast_setup_failed = true;
						}
						else
						{
							for (i = 0; i < r_actives; i++)
							{
								index = actives_inactives_ignored[i];
								lu_sub_solver.input_vec[i] = full_b[index];
							}
							begin_of_while = true;
						}
						break;
					}
				}
			}
			if (!fast_setup_failed)
			{
				return;
			}
		}
		r_actives = 0;
		ignored_pos = 0;
		lu_sub_solver.n_sub = 0;
	}

	private IVP_RETURN_TYPE full_setup()
	{
		int i;
		lu_sub_solver.n_sub = r_actives;

		for (i = 0; i < aligned_size; i++)
		{
			reset_x[i] = 0.0f;
		}

		do_a_little_random_permutation();
		if (setup_l_u_solver() == IVP_OK)
		{
			sub_solver_status = 0;
			lu_sub_solver.solve_lin_equ();
			for (i = 0; i < r_actives; i++)
			{
				int index = actives_inactives_ignored[i];
				reset_x[index] = lu_sub_solver.out_vec[i];
			}
		}
		else
		{
			sub_solver_status = 2;

			lcs_bubble_sort_x_vals();
			do_a_little_random_permutation();

			sub_solver_mat.columns = r_actives;
			sub_solver_mat.calc_aligned_row_len();

			for (i = 0; i < r_actives; i++)
			{
				int index = actives_inactives_ignored[i];
				sub_solver_mat.desired_vector[i] = full_b[index];

				int j;
				for (j = 0; j < r_actives; j++)
				{
					int index2 = actives_inactives_ignored[j];
					sub_solver_mat.matrix_values[i * sub_solver_mat.aligned_row_len + j] = this.full_A[index * aligned_size + index2];
				}
			}
			IVP_RETURN_TYPE ret_val = sub_solver_mat.solve_great_matrix_many_zero();

			if (ret_val != IVP_OK)
			{
				return ret_val;
			}

			for (i = 0; i < r_actives; i++)
			{
				int index = actives_inactives_ignored[i];
				reset_x[index] = sub_solver_mat.result_vector[i];
			}
		}

		get_values_when_setup();

		if (full_setup_test_ranges() > 0)
		{
			return full_setup();
		}

		return IVP_OK;
	}

	private void move_variable_to_end(int var_nr)
	{
		int i;
		for (i = var_nr + 1; i < n_variables; i++)
		{
			exchange_lcs_variables(i - 1, i);
		}
	}

	private int full_setup_test_ranges()
	{
		int illegal_vars = 0;
		int i;
		for (i = 0; i < r_actives; i++)
		{
			if (full_x[actives_inactives_ignored[i]] < SOLVER_EPS)
			{
				if (full_x[actives_inactives_ignored[i]] > -SOLVER_EPS)
				{
					full_x[actives_inactives_ignored[i]] = 0.0f;
					exchange_lcs_variables(i, r_actives - 1);
				}
				else
				{
					move_variable_to_end(i);
					illegal_vars++;
					ignored_pos--;
				}
				i--;
				r_actives--;
				lu_sub_solver.n_sub--;
				sub_solver_status = 1;
			}
		}
		for (i = r_actives; i < ignored_pos; i++)
		{
			if (accel[actives_inactives_ignored[i]] < 0.0f)
			{
				move_variable_to_end(i);
				i--;
				ignored_pos--;
			}
		}
		return illegal_vars;
	}
}

public partial class IVP_Incr_L_U_Matrix
{
	public IVP_RETURN_TYPE normize_row_L(int row_nr)
	{
		int @base = row_nr * aligned_row_len;
		IVP_DOUBLE val = L_matrix[@base + row_nr];
		if (IVP_Inline_Math.fabsd(val) < MATRIX_EPS)
		{
			return IVP_FAULT;
		}
		IVP_DOUBLE inv_val = 1.0f / val;

		IVP_VecFPU.fpu_multiply_row(L_matrix, @base, inv_val, n_sub, false);

		L_matrix[@base + row_nr] = 1.0f;
		return IVP_OK;
	}

	public IVP_RETURN_TYPE normize_row(int row_nr)
	{
		int row_base = row_nr * aligned_row_len;
		IVP_DOUBLE val = U_matrix[row_base + row_nr];
		if (IVP_Inline_Math.fabsd(val) < MATRIX_EPS)
		{
			return IVP_FAULT;
		}
		IVP_DOUBLE inv_val = 1.0f / val;
		IVP_VecFPU.fpu_multiply_row(L_matrix, row_base, inv_val, n_sub, false);
		IVP_VecFPU.fpu_multiply_row(U_matrix, row_base + row_nr + 1, inv_val, n_sub - row_nr - 1, false);

		U_matrix[row_base + row_nr] = 1.0f;
		return IVP_OK;
	}

	public void exchange_rows_l_u(int pivot_col, int exchange)
	{
		int base_a = pivot_col * aligned_row_len;
		int base_b = exchange * aligned_row_len;

		IVP_VecFPU.fpu_exchange_rows(U_matrix, base_a + pivot_col, U_matrix, base_b + pivot_col, n_sub - pivot_col, false);
		IVP_VecFPU.fpu_exchange_rows(L_matrix, base_a, L_matrix, base_b, n_sub, false);
	}

	public void pivot_search_l_u(int col_nr)
	{
		IVP_DOUBLE biggest = IVP_Inline_Math.fabsd(U_matrix[col_nr * aligned_row_len + col_nr]);
		int pivot_row = col_nr;

		for (int i = n_sub - 1; i > col_nr; i--)
		{
			IVP_DOUBLE new_val = IVP_Inline_Math.fabsd(U_matrix[i * aligned_row_len + col_nr]);
			if (new_val > biggest)
			{
				pivot_row = i;
				biggest = new_val;
			}
		}

		if (pivot_row != col_nr)
		{
			exchange_rows_l_u(col_nr, pivot_row);
		}
	}

	public void add_neg_row_to_row_l_u(int pivot_row, int dest_row, IVP_DOUBLE factor)
	{
		int base_a = pivot_row * aligned_row_len;
		int base_b = dest_row * aligned_row_len;

		IVP_VecFPU.fpu_add_multiple_row(U_matrix, base_b + pivot_row + 1, U_matrix, base_a + pivot_row + 1, -factor, n_sub - pivot_row - 1, false);
		IVP_VecFPU.fpu_add_multiple_row(L_matrix, base_b, L_matrix, base_a, -factor, n_sub, false);
		U_matrix[base_b + pivot_row] = 0.0f;
	}

	public void subtract_row_L(int from, int dest, IVP_DOUBLE factor)
	{
		int base_a = from * aligned_row_len;
		int base_b = dest * aligned_row_len;
		IVP_VecFPU.fpu_add_multiple_row(L_matrix, base_b, L_matrix, base_a, -factor, n_sub, false);

		L_matrix[base_b + from] = 0.0f;
	}

	public IVP_RETURN_TYPE l_u_decomposition_with_pivoting()
	{
		if (n_sub == 0)
		{
			return IVP_OK;
		}

		int i;
		for (i = n_sub - 1; i >= 0; i--)
		{
			int @base = i * aligned_row_len;
			IVP_VecFPU.fpu_set_row_to_zero(L_matrix, @base, n_sub, false);
			L_matrix[@base + i] = 1.0f;
		}

		int rows_to_do;
		for (rows_to_do = 1; rows_to_do < n_sub; rows_to_do++)
		{
			int pivot_elem = rows_to_do - 1;
			pivot_search_l_u(pivot_elem);
			if (normize_row(pivot_elem) == IVP_FAULT)
			{
				return IVP_FAULT;
			}

			for (int rows_become_zero = n_sub - 1; rows_become_zero >= rows_to_do; rows_become_zero--)
			{
				IVP_DOUBLE factor = U_matrix[rows_become_zero * aligned_row_len + pivot_elem];
				if (factor != 0.0f)
				{
					add_neg_row_to_row_l_u(pivot_elem, rows_become_zero, factor);
				}
			}
		}
		if (normize_row(n_sub - 1) == IVP_FAULT)
		{
			return IVP_FAULT;
		}
		return IVP_OK;
	}

	public IVP_RETURN_TYPE increment_l_u()
	{
		int i;
		for (i = n_sub - 1; i >= 0; i--)
		{
			int original_index = i;
			mult_vec[i] = input_vec[original_index];
		}

		mult_vec_with_L();

		for (i = n_sub - 1; i >= 0; i--)
		{
			U_matrix[i * aligned_row_len + n_sub] = temp_vec[i];
		}

		for (i = n_sub - 1; i >= 0; i--)
		{
			L_matrix[i * aligned_row_len + n_sub] = 0.0f;
		}
		IVP_VecFPU.fpu_set_row_to_zero(L_matrix, n_sub * aligned_row_len, n_sub, false);

		L_matrix[n_sub * aligned_row_len + n_sub] = 1.0f;

		int base_row = n_sub * aligned_row_len;

		n_sub++;
		for (i = 0; i < n_sub - 1; i++)
		{
			IVP_DOUBLE factor = U_matrix[base_row + i];
			add_neg_row_to_row_l_u(i, n_sub - 1, factor);
		}

		IVP_RETURN_TYPE ret = normize_row(n_sub - 1);
		return ret;
	}

	public IVP_RETURN_TYPE decrement_l_u(int del_nr)
	{
		int i;
		exchange_columns_L(del_nr, n_sub - 1);
		exchange_columns_U(del_nr, n_sub - 1);

		for (i = n_sub - 2; i > del_nr; i--)
		{
			IVP_DOUBLE factor = U_matrix[i * aligned_row_len + del_nr];
			if (factor != 0.0f)
			{
				add_neg_row_L(n_sub - 1, i, factor);
			}
			U_matrix[i * aligned_row_len + del_nr] = 0.0f;
		}
		if (normize_row(del_nr) != IVP_OK)
		{
			add_neg_row_L(n_sub - 1, del_nr, -1.0f);
			U_matrix[del_nr * aligned_row_len + del_nr] = 1.0f;
		}

		for (i = del_nr; i < n_sub - 1; i++)
		{
			IVP_DOUBLE factor = U_matrix[(n_sub - 1) * aligned_row_len + i];
			if (factor != 0.0f)
			{
				add_neg_row_to_row_l_u(i, n_sub - 1, factor);
			}
		}

		if (normize_row_L(n_sub - 1) != IVP_OK)
		{
			n_sub--;
			return IVP_FAULT;
		}

		del_nr = n_sub - 1;
		for (i = del_nr - 1; i >= 0; i--)
		{
			IVP_DOUBLE factor = L_matrix[i * aligned_row_len + del_nr];
			if (factor != 0.0f)
			{
				subtract_row_L(del_nr, i, factor);
			}
		}

		n_sub--;
		return IVP_OK;
	}

	public void exchange_columns_L(int col0, int col1)
	{
		int i;
		for (i = 0; i < n_sub; i++)
		{
			IVP_DOUBLE temp_val;

			temp_val = L_matrix[i * aligned_row_len + col0];
			L_matrix[i * aligned_row_len + col0] = L_matrix[i * aligned_row_len + col1];
			L_matrix[i * aligned_row_len + col1] = temp_val;
		}
	}

	public void exchange_columns_U(int col0, int col1)
	{
		int i;
		for (i = 0; i < n_sub; i++)
		{
			IVP_DOUBLE temp_val;

			temp_val = U_matrix[i * aligned_row_len + col0];
			U_matrix[i * aligned_row_len + col0] = U_matrix[i * aligned_row_len + col1];
			U_matrix[i * aligned_row_len + col1] = temp_val;
		}
	}

	public void mult_vec_with_L()
	{
		int i;
		for (i = n_sub - 1; i >= 0; i--)
		{
			IVP_DOUBLE sum = IVP_VecFPU.fpu_large_dot_product(L_matrix, i * aligned_row_len, mult_vec, 0, n_sub, true);
			temp_vec[i] = sum;
		}
	}

	public void solve_vec_with_U()
	{
		int i;
		for (i = n_sub - 1; i >= 0; i--)
		{
			IVP_DOUBLE leftsum = 0.0f;
			int j;
			for (j = n_sub - 1; j > i; j--)
			{
				leftsum += U_matrix[i * aligned_row_len + j] * temp_vec[j];
			}
			IVP_DOUBLE res = temp_vec[i] - leftsum;
			temp_vec[i] = res;
			out_vec[i] = res;
		}
	}

	public void solve_lin_equ()
	{
		int i;
		for (i = n_sub - 1; i >= 0; i--)
		{
			mult_vec[i] = input_vec[i];
		}
		mult_vec_with_L();
		solve_vec_with_U();
	}

	public void add_neg_row_L(int source_row, int dest_row, IVP_DOUBLE factor)
	{
		int base_a = source_row * aligned_row_len;
		int base_b = dest_row * aligned_row_len;

		IVP_VecFPU.fpu_add_multiple_row(L_matrix, base_b, L_matrix, base_a, -factor, n_sub, false);
	}
}
