global using static Liberty.Physics.ivp_great_matrix;
global using static Liberty.Physics.IVP_2P_RET;

namespace Liberty.Physics;

public static partial class ivp_great_matrix
{
	public const int IVP_MAX_GREAT_MATRIX_SIZE = 2048;
	public const int IVP_VECFPU_SIZE = 4;
	public const int IVP_VECFPU_LD = 2;
	public const uint IVP_VECFPU_MASK = 0xfffffffc;
	public const int IVP_VECFPU_MEM_MASK = ~0x0f;
	public const int IVP_VECFPU_MEMSHIFT = 2;
}

public enum IVP_2P_RET
{
	IVP_2P_SIGMA_TRUE,
	IVP_2P_SIGMA_FALSE,
	IVP_2P_ILLEGAL,
}

public unsafe partial class IVP_Incr_L_U_Matrix
{
	public IVP_DOUBLE MATRIX_EPS;
	public IVP_DOUBLE* L_matrix;
	public IVP_DOUBLE* U_matrix;
	public int* index_pos_contains;
	public int* inv_index_pos_contains;
	public IVP_DOUBLE* input_vec;
	public IVP_DOUBLE* out_vec;
	public IVP_DOUBLE* temp_vec;
	public IVP_DOUBLE* mult_vec;
	public int aligned_row_len;
	public int n_sub;
}

public unsafe partial class IVP_Great_Matrix_Many_Zero
{
	public IVP_DOUBLE MATRIX_EPS;
	public int columns;
	public int aligned_row_len;
	public IVP_DOUBLE* matrix_values;
	public IVP_DOUBLE* desired_vector;
	public IVP_DOUBLE* result_vector;

	public void calc_aligned_row_len()
	{
		aligned_row_len = (int)((uint)(columns + IVP_VECFPU_SIZE - 1) & IVP_VECFPU_MASK);
	}
}

public unsafe partial class IVP_Linear_Constraint_Solver
{
	internal IVP_DOUBLE SOLVER_EPS;
	internal IVP_DOUBLE GAUSS_EPS;
	internal IVP_DOUBLE TEST_EPS;
	internal IVP_DOUBLE MAX_STEP_LEN;
	internal IVP_DOUBLE* full_A;
	internal IVP_DOUBLE* full_b;
	internal IVP_DOUBLE* temp;
	internal IVP_DOUBLE* full_x;
	internal IVP_DOUBLE* delta_f;
	internal IVP_DOUBLE* accel;
	internal IVP_DOUBLE* delta_accel;
	internal IVP_DOUBLE* reset_x;
	internal IVP_DOUBLE* reset_accel;
	internal int* actives_inactives_ignored;
	internal int* variable_is_found_at;
	internal int n_variables;
	internal int aligned_size;
	internal int r_actives;
	internal int aligned_sub_size;
	internal int ignored_pos;
	internal int debug_lcs;
	internal int debug_no_lu_count;
	internal int first_permute_index;
	internal int second_permute_index;
	internal int first_permute_ignored;
	internal int second_permute_ignored;
	internal int sub_solver_status;
	internal IVP_Incr_L_U_Matrix lu_sub_solver = new IVP_Incr_L_U_Matrix();
	internal IVP_Great_Matrix_Many_Zero sub_solver_mat = new IVP_Great_Matrix_Many_Zero();
	internal IVP_Great_Matrix_Many_Zero full_solver_mat = new IVP_Great_Matrix_Many_Zero();
	internal IVP_Great_Matrix_Many_Zero debug_mat = new IVP_Great_Matrix_Many_Zero();
	internal IVP_Great_Matrix_Many_Zero inv_mat = new IVP_Great_Matrix_Many_Zero();
}
