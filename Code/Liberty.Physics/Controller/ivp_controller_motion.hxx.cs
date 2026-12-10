namespace Liberty.Physics;

public partial class IVP_Template_Controller_Motion
{
	public IVP_FLOAT force_factor;
	public IVP_FLOAT damp_factor;
	public IVP_FLOAT torque_factor;
	public IVP_FLOAT angular_damp_factor;
	public IVP_U_Float_Point max_translation_force;
	public IVP_FLOAT max_torque;
}

public partial class IVP_Controller_Motion : IVP_Controller_Independent
{
	protected IVP_U_Point target_pos_ws;
	protected IVP_U_Quat target_q_world_f_core;
	protected IVP_U_Float_Point max_translation_force;
	protected IVP_U_Float_Point max_torque;
	protected IVP_FLOAT force_factor;
	protected IVP_FLOAT damp_factor;
	protected IVP_FLOAT torque_factor;
	protected IVP_FLOAT angular_damp_factor;

	protected IVP_Environment l_environment;
	protected IVP_Real_Object real_object;
	protected IVP_Core core;

	public virtual IVP_CONTROLLER_PRIORITY get_controller_priority() { return IVP_CP_MOTION; }

	public virtual void reset_time(IVP_Time offset) { }

	public ref readonly IVP_U_Float_Point get_max_torque() { return ref max_torque; }
	public ref readonly IVP_U_Float_Point get_max_translation_force() { return ref max_translation_force; }
	public IVP_FLOAT get_force_factor() { return force_factor; }
	public IVP_FLOAT get_damp_factor() { return damp_factor; }
	public IVP_FLOAT get_torque_factor() { return torque_factor; }
	public IVP_FLOAT get_angular_damp_factor() { return angular_damp_factor; }
	public ref readonly IVP_U_Point get_target_position_ws() { return ref target_pos_ws; }
	public ref readonly IVP_U_Quat get_target_orientation() { return ref target_q_world_f_core; }

	public void set_force_factor(IVP_FLOAT new_val) { force_factor = new_val; }
	public void set_damp_factor(IVP_FLOAT new_val) { damp_factor = new_val; }
	public void set_torque_factor(IVP_FLOAT new_val) { torque_factor = new_val; }
	public void set_angular_damp_factor(IVP_FLOAT new_val) { angular_damp_factor = new_val; }
}
