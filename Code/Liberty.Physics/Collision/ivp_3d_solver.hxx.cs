global using static Liberty.Physics.ivp_3d_solver;

using System;

namespace Liberty.Physics;

public static class ivp_3d_solver
{
	public const int IVP_3D_SOLVER_MAX_STEPS_PER_PSI = 20;
	public const int IVP_3D_SOLVER_PSIS_PER_SECOND = ((int)(1.0f / IVP_MAX_DELTA_PSI_TIME));
}

public partial class IVP_U_Matrix_Cache
{
	public IVP_Real_Object @object;
	public IVP_Core core;

	public enum M_Source : byte
	{
		M_NULL,
		M_MATRIZES,
		M_CACHE_OBJECT,
	}

	public readonly M_Source[] m_world_f_object = new M_Source[IVP_3D_SOLVER_MAX_STEPS_PER_PSI + 1];
	private IVP_Cache_Object m_world_f_object_cache;

	public readonly IVP_U_Matrix[] matrizes = new IVP_U_Matrix[IVP_3D_SOLVER_MAX_STEPS_PER_PSI + 1];

	public ref IVP_U_Matrix get_m_world_f_object(int index)
	{
		switch (m_world_f_object[index])
		{
			case M_Source.M_MATRIZES: return ref matrizes[index];
			case M_Source.M_CACHE_OBJECT: return ref m_world_f_object_cache.m_world_f_object;
			default: throw ivp_fatal_error();
		}
	}

	public ref IVP_U_Matrix calc_matrix_at(IVP_Time t, int index)
	{
		if (m_world_f_object[index] == M_Source.M_NULL)
		{
			m_world_f_object[index] = M_Source.M_MATRIZES;
			@object.calc_at_matrix(t, ref get_m_world_f_object(index));
		}
		return ref get_m_world_f_object(index);
	}

	public ref IVP_U_Matrix calc_matrix_at_now()
	{
		return ref get_m_world_f_object(0);
	}

	private void p_init(IVP_Cache_Object co)
	{
		@object = co.@object;
		core = @object.get_core();
		m_world_f_object_cache = co;
		if (!IVP_MTIS_SIMULATED(@object.get_movement_state()))
		{
			for (int i = IVP_3D_SOLVER_MAX_STEPS_PER_PSI; i >= 0; i--)
			{
				m_world_f_object[i] = M_Source.M_CACHE_OBJECT;
			}
		}
		else
		{
			for (int i = IVP_3D_SOLVER_MAX_STEPS_PER_PSI; i > 0; i--)
			{
				m_world_f_object[i] = M_Source.M_NULL;
			}
			m_world_f_object[0] = M_Source.M_CACHE_OBJECT;
		}
	}

}

public abstract partial class IVP_3D_Solver
{
	public abstract IVP_DOUBLE get_value(ref IVP_U_Matrix A_w_f_c, ref IVP_U_Matrix B_w_f_c);

	public IVP_DOUBLE max_deviation;
	public IVP_DOUBLE inv_max_deviation;

	public void set_max_deviation(IVP_DOUBLE dev)
	{
		max_deviation = dev; inv_max_deviation = 1.0f / max_deviation;
	}

}
