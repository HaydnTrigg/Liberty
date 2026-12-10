global using static Liberty.Physics.IVP_GOLEM_PROBLEM;

namespace Liberty.Physics;

public enum IVP_GOLEM_PROBLEM
{
	IVP_GP_FAR_DISTANCE,
	IVP_GP_BIG_ANGLE,
	IVP_GP_TIME_BY_DISTANCE_TOO_LONG,
}

public partial class IVP_Template_Controller_Golem : IVP_Template_Controller_Motion
{
	public IVP_FLOAT max_delta_position;
	public IVP_FLOAT max_delta_orientation;
	public IVP_FLOAT max_integrated_delta_position;
	public IVP_FLOAT max_golem_force;
	public IVP_FLOAT filter_dtime;
}

public abstract partial class IVP_Controller_Golem : IVP_Controller_Motion
{
	protected IVP_FLOAT integrated_delta_position;
	protected IVP_Time time_of_prime_position;
	protected IVP_Time time_of_prime_orientation_0;
	protected IVP_FLOAT i_delta_prime_orientation_time;
	protected IVP_BOOL angular_velocity_set;
	protected IVP_U_Quat prime_orientation_0;
	protected IVP_U_Quat prime_orientation_1;
	protected IVP_U_Point prime_position_ws;
	protected IVP_U_Float_Point velocity_ws;

	protected IVP_FLOAT max_delta_position;
	protected IVP_FLOAT max_delta_orientation;
	protected IVP_FLOAT max_integrated_delta_position;
	protected IVP_FLOAT max_golem_force;
	protected IVP_FLOAT filter_dtime;

	public abstract IVP_RETURN_TYPE resolve_for_problem(IVP_Event_Sim event_sim, IVP_GOLEM_PROBLEM problem);
}
