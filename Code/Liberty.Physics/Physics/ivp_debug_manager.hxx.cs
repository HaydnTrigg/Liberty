namespace Liberty.Physics;

public partial class IVP_Debug_Manager
{
	public ivp_u_bool psi_synchrone;
	public ivp_u_bool disable_mindists;
	public ivp_u_bool disable_friction;
	public ivp_u_bool debug_impact;
	public ivp_u_bool debug_mindist;
	public ivp_u_bool debug_friction;
	public ivp_u_bool disable_core_dampening;
	public ivp_u_bool display_statistic;
	public ivp_u_bool display_debug_vectors;
	public IVP_DOUBLE all_time_impacts;
	public IVP_DOUBLE psi_counter;
	public IVP_FLOAT last_impact_translation_speed_normal;
	public IVP_FLOAT last_impact_rot_speed_normal;
	public IVP_FLOAT last_impact_rot_speed_whole;
	public nint out_deb_file;
	public int file_nr;
	public IVP_BOOL file_out_impacts;
	public IVP_BOOL debug_imp_sys;
	public IVP_BOOL revolve_deb_file;
	public IVP_BOOL check_fs;
	public int arbitrary_counter;
	public int arbitrary_flag;
}
