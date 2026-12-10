namespace Liberty.Physics;

public partial class IVP_Anomaly_Limits
{
	public IVP_FLOAT max_velocity;
	public int max_collisions_per_psi;
	public IVP_FLOAT max_angular_velocity_per_psi;

	public IVP_FLOAT get_max_velocity() { return max_velocity; }
	public IVP_FLOAT get_max_angular_velocity_per_psi() { return max_angular_velocity_per_psi; }
	public int get_max_collisions_per_psi() { return max_collisions_per_psi; }
}

public partial class IVP_Anomaly_Manager
{
}
