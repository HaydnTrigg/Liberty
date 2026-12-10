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
}
