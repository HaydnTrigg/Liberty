global using static Liberty.Physics.ivp_mindist_minimize;

using System;

namespace Liberty.Physics;

public static class ivp_mindist_minimize
{
	public const int IVP_LOOP_LIST_SIZE = 256;
}

public struct IVP_MM_Loop_Hash_Struct
{
	public IVP_Compact_Edge edge_a;
	public IVP_SYNAPSE_POLYGON_STATUS status_a;
	public IVP_Compact_Edge edge_b;
	public IVP_SYNAPSE_POLYGON_STATUS status_b;
}

public partial class IVP_Mindist_Minimize_Solver
{

	protected void swap_synapses() { mindist.synapse_sort_flag ^= 1; }

	protected void sort_synapses(IVP_Synapse a)
	{
		if (a != mindist.get_sorted_synapse(0)) swap_synapses();
	}

	protected static Func<IVP_Mindist_Minimize_Solver, IVP_MRC_TYPE>[,] mms_function_table = new Func<IVP_Mindist_Minimize_Solver, IVP_MRC_TYPE>[(int)IVP_ST_MAX_LEGAL, (int)IVP_ST_MAX_LEGAL];

	public IVP_Mindist mindist;
	public int P_Finish_Counter;

	public IVP_U_Point pos_opposite_BacksideOs;

	public IVP_MM_Loop_Hash_Struct[] loop_hash = new IVP_MM_Loop_Hash_Struct[IVP_LOOP_LIST_SIZE];
	public int loop_hash_size;

	public IVP_Mindist_Minimize_Solver(IVP_Mindist md)
	{
		mindist = md;
		loop_hash_size = 0;
		P_Finish_Counter = IVP_MAX_MINIMIZE_BEFORE_HASH_CHECK;
	}

	public IVP_MRC_TYPE recalc_mindist_sub()
	{
		IVP_SYNAPSE_POLYGON_STATUS s0 = mindist.get_sorted_synapse(0).get_status();
		IVP_SYNAPSE_POLYGON_STATUS s1 = mindist.get_sorted_synapse(1).get_status();
		IVP_MRC_TYPE ret = mms_function_table[(int)s0, (int)s1](this);
		return ret;
	}
}
