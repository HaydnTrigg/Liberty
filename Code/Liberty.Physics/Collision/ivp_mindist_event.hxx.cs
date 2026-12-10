using System;

namespace Liberty.Physics;

public unsafe partial class IVP_Mindist_Event_Solver
{
	public IVP_DOUBLE sum_max_surface_rot_speed;
	public IVP_DOUBLE projected_center_speed;
	public IVP_DOUBLE max_coll_speed;
	public IVP_DOUBLE worst_case_speed;
	public IVP_Mindist mindist;
	public IVP_Environment environment;
	public IVP_Time t_now;
	public IVP_Time t_max;

	public IVP_COLL_TYPE event_type_out;
	public IVP_Time event_time_out;

	protected static Action<IVP_Mindist_Event_Solver>[,] mim_function_table = new Action<IVP_Mindist_Event_Solver>[(int)IVP_ST_MAX_LEGAL, (int)IVP_ST_MAX_LEGAL];

	public void calc_time_of_next_event()
	{
		IVP_SYNAPSE_POLYGON_STATUS s0 = mindist.get_sorted_synapse(0).get_status();
		IVP_SYNAPSE_POLYGON_STATUS s1 = mindist.get_sorted_synapse(1).get_status();
		mim_function_table[(int)s0, (int)s1](this);
	}
}
