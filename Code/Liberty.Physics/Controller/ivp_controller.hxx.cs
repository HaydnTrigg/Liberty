global using static Liberty.Physics.IVP_CONTROLLER_PRIORITY;

namespace Liberty.Physics;

public enum IVP_CONTROLLER_PRIORITY
{
	IVP_CP_NONE = -1,

	IVP_CP_STATIC_FRICTION = 0,

	IVP_CP_CONSTRAINTS_MIN = 400,
	IVP_CP_CONSTRAINTS = 405,
	IVP_CP_CONSTRAINTS_MAX = 410,

	IVP_CP_STIFF_SPRINGS = 460,
	IVP_CP_FLOATING = 470,

	IVP_CP_MOTION = 500,

	IVP_CP_DYNAMIC_FRICTION = 600,

	IVP_CP_GRAVITY = 1000,

	IVP_CP_SPRING = 1400,
	IVP_CP_ACTUATOR = 1500,
	IVP_CP_FORCEFIELDS = 1600,

	IVP_CP_ENERGY_FRICTION = 2000,
}

public class IVP_Event_Sim
{
	public IVP_DOUBLE delta_time;
	public IVP_DOUBLE i_delta_time;
	public IVP_Environment environment;
	public IVP_Simulation_Unit sim_unit;

	public IVP_Event_Sim(IVP_Environment env, IVP_DOUBLE dtime)
	{
		environment = env;
		if (dtime > P_FLOAT_EPS)
		{
			delta_time = dtime;
			i_delta_time = 1.0f / dtime;
		}
		else
		{
			delta_time = env.get_delta_PSI_time(); i_delta_time = env.get_inv_delta_PSI_time();
		}
	}

	public IVP_Event_Sim(IVP_Environment env)
	{
		environment = env; delta_time = env.get_delta_PSI_time(); i_delta_time = env.get_inv_delta_PSI_time();
	}
}

public interface IVP_Controller
{
	void core_is_going_to_be_deleted_event(IVP_Core core) { }

	IVP_DOUBLE get_minimum_simulation_frequency() { return 1.0f; }

	IVP_U_Vector<IVP_Core> get_associated_controlled_cores();

	void reset_time(IVP_Time offset) { }

	void do_simulation_controller(IVP_Event_Sim es, IVP_U_Vector<IVP_Core> core_list);

	IVP_CONTROLLER_PRIORITY get_controller_priority();
}

public interface IVP_Controller_Independent : IVP_Controller
{
	IVP_U_Vector<IVP_Core> IVP_Controller.get_associated_controlled_cores() { return ivp_controller.empty_list; }
}

public interface IVP_Controller_Dependent : IVP_Controller
{
}

public static partial class ivp_controller
{
	public static readonly IVP_U_Vector<IVP_Core> empty_list = new IVP_U_Vector<IVP_Core>();
}

public partial class IVP_Standard_Gravity_Controller : IVP_Controller_Independent
{
	public IVP_U_Float_Point grav_vec;

	public virtual IVP_CONTROLLER_PRIORITY get_controller_priority() { return IVP_CP_GRAVITY; }
	public virtual void core_is_going_to_be_deleted_event(IVP_Core core) { }
}

public partial class IVP_Controller_Manager
{
	public IVP_Environment l_environment;

	public IVP_Controller_Manager(IVP_Environment env) { l_environment = env; }
}
