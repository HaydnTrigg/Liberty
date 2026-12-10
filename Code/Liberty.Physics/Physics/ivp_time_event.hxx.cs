namespace Liberty.Physics;

public partial class IVP_Time_Event
{
	public int index;

	public IVP_Time_Event() { }

	public virtual void simulate_time_event(IVP_Environment env) { throw ivp_fatal_error(); }
}
