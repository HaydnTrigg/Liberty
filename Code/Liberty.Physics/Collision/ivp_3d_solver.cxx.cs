using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public abstract partial class IVP_3D_Solver
{
	protected IVP_Time calc_nullstelle(IVP_Time t0, IVP_Time t1, IVP_DOUBLE value, IVP_DOUBLE v0, IVP_DOUBLE v1, IVP_Real_Object solver_a, IVP_Real_Object solver_b)
	{

		IVP_U_Matrix A = default, B = default;

		int counter = 0;
		while (true)
		{
			IVP_DOUBLE dv = v1 - v0;
			IVP_Time tt;

			tt = t0;
			tt += (value - v0) * (t1 - t0) / dv;

			if ((counter & 0x3) == 3)
			{
				if (counter > 64) return t0;
				const IVP_DOUBLE ratio = 0.25f;
				const IVP_DOUBLE inv_ratio = 1.0f - ratio;
				IVP_DOUBLE dt0 = t0 - tt;
				IVP_DOUBLE dt1 = t1 - tt;

				IVP_DOUBLE mid2 = dt0 + dt1;

				tt += mid2 * (inv_ratio * 0.5f);
			}

			solver_a.calc_at_matrix(tt, ref A);
			solver_b.calc_at_matrix(tt, ref B);
			IVP_DOUBLE vv = get_value(ref A, ref B);

			if (IVP_Inline_Math.fabsd(vv - value) < IVP_3D_SOLVER_NULLSTELLE_EPS)
			{
				return tt;
			}
			counter++;
			if (vv >= value)
			{
				v0 = vv;
				t0 = tt;
			}
			else
			{
				v1 = vv;
				t1 = tt;
			}
		}
	}

	public IVP_BOOL find_first_t_for_value_max_dev(IVP_DOUBLE value, IVP_Time t_now, IVP_Time t_max, int t_now_cache_index,
		IVP_U_Matrix_Cache mc_A, IVP_U_Matrix_Cache mc_B, ref IVP_DOUBLE opt_val_at_t_now, ref IVP_Time t_out)
	{

		IVP_DOUBLE v0;

		if (!Unsafe.IsNullRef(ref opt_val_at_t_now))
		{
			v0 = opt_val_at_t_now;
		}
		else
		{
			ref IVP_U_Matrix A = ref mc_A.calc_matrix_at_now(t_now, 0);
			ref IVP_U_Matrix B = ref mc_B.calc_matrix_at_now(t_now, 0);
			v0 = get_value(ref A, ref B);
		}

		if (v0 <= value)
		{
			t_out = t_now;
			return IVP_TRUE;
		}

		IVP_Time t0 = t_now;
		int cache1_index = t_now_cache_index;

		while (true)
		{
			IVP_DOUBLE t_step = (v0 - value) * inv_max_deviation;
			if (t0 - t_max + t_step > 0.0f)
			{
				return IVP_FALSE;
			}

			t_step += t_step;

			if (t0 - t_max + t_step > 0.0f)
			{
				t_step = t_max - t0 + P_RES_EPS;
			}
			else if (t_step < 0.0)
			{
				t_step = 0.0f;
			}

			int int_t_step = ToInt(t_step * (IVP_3D_SOLVER_MAX_STEPS_PER_PSI * IVP_3D_SOLVER_PSIS_PER_SECOND));

			if (int_t_step < 1)
			{
				int_t_step = 1;
			}
			cache1_index += int_t_step;

			IVP_DOUBLE d_tstep = int_t_step * (1.0f / (IVP_3D_SOLVER_MAX_STEPS_PER_PSI * IVP_3D_SOLVER_PSIS_PER_SECOND));
			IVP_Time t1 = t0; t1 += d_tstep;
			ref IVP_U_Matrix A = ref mc_A.calc_matrix_at(t1, cache1_index);
			ref IVP_U_Matrix B = ref mc_B.calc_matrix_at(t1, cache1_index);
			IVP_DOUBLE v1 = get_value(ref A, ref B);

			if (v1 <= value)
			{
				IVP_Time t = calc_nullstelle(t0, t1, value, v0, v1, mc_A.@object, mc_B.@object);
				if (t - t_max > 0.0f)
				{
					return IVP_FALSE;
				}
				t_out = t;
				return IVP_TRUE;
			}
			if (cache1_index == IVP_3D_SOLVER_MAX_STEPS_PER_PSI) return IVP_FALSE;
			t0 = t1;
			v0 = v1;
		}
	}

	public IVP_BOOL find_first_t_for_value_coll(IVP_DOUBLE value, IVP_DOUBLE value2, IVP_Time t_now, IVP_Time t_max,
		IVP_U_Matrix_Cache mc_A, IVP_U_Matrix_Cache mc_B, ref IVP_DOUBLE opt_val_at_t_now, ref IVP_Time t_out)
	{

		IVP_DOUBLE tnow_val;
		{
			ref IVP_U_Matrix A = ref mc_A.calc_matrix_at_now(t_now, 0);
			ref IVP_U_Matrix B = ref mc_B.calc_matrix_at_now(t_now, 0);
			if (Unsafe.IsNullRef(ref opt_val_at_t_now))
			{
				tnow_val = get_value(ref A, ref B);
			}
			else
			{
				tnow_val = opt_val_at_t_now;
			}
		}

		if (tnow_val > value)
		{
			return find_first_t_for_value_max_dev(value, t_now, t_max, 0 , mc_A, mc_B, ref tnow_val, ref t_out);
		}

		IVP_DOUBLE inv_max_dev = 1.0f / max_deviation;

		IVP_DOUBLE v0 = tnow_val;
		IVP_Time t0 = t_now;
		int cache1_index = 0;

		while (t0 - t_max < 0.0f)
		{
			IVP_DOUBLE t_step = (v0 - value2) * inv_max_dev;

			if (t0 - t_max + t_step > 0.0f)
			{
				t_step = t_max - t0 + P_RES_EPS;
			}
			else if (t_step < 0.0f)
			{
				t_step = 0.0f;
			}

			int int_t_step = ToInt(t_step * (IVP_3D_SOLVER_MAX_STEPS_PER_PSI * IVP_3D_SOLVER_PSIS_PER_SECOND));
			if (int_t_step < 1) int_t_step = 1;

			IVP_Time t1;
			IVP_DOUBLE real_t_step = int_t_step * (1.0f / (IVP_3D_SOLVER_MAX_STEPS_PER_PSI * IVP_3D_SOLVER_PSIS_PER_SECOND));
			t1 = t0 + real_t_step;
			cache1_index += int_t_step;
			ref IVP_U_Matrix A = ref mc_A.calc_matrix_at(t1, cache1_index);
			ref IVP_U_Matrix B = ref mc_B.calc_matrix_at(t1, cache1_index);

			IVP_DOUBLE v1 = get_value(ref A, ref B);

			if (v1 > value)
			{
				if (t1 - t_max > 0.0f) return IVP_FALSE;
				IVP_DOUBLE t1_val = v1;
				return find_first_t_for_value_max_dev(value, t1, t_max, cache1_index,
					mc_A, mc_B, ref t1_val, ref t_out);
			}
			if (v1 <= tnow_val)
			{
				t_out = t0;
				return IVP_TRUE;
			}

			t0 = t1;
			v0 = v1;
		}

		return IVP_FALSE;
	}
}
