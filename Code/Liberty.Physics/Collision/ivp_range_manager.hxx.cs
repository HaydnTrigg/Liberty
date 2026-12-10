namespace Liberty.Physics;

public partial class IVP_Range_Manager
{
	private IVP_BOOL bound_to_environment;

	public IVP_Environment environment;

	public IVP_DOUBLE look_ahead_time_intra;
	public IVP_DOUBLE look_ahead_max_radius_intra;
	public IVP_DOUBLE look_ahead_min_distance_intra;
	public IVP_DOUBLE look_ahead_max_distance_intra;
	public IVP_DOUBLE look_ahead_min_seconds_intra;

	public IVP_DOUBLE look_ahead_time_world;
	public IVP_DOUBLE look_ahead_max_radius_world;
	public IVP_DOUBLE look_ahead_min_distance_world;
	public IVP_DOUBLE look_ahead_max_distance_world;
	public IVP_DOUBLE look_ahead_min_seconds_world;

}
