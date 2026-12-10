namespace Liberty.Physics;

public partial class IVP_Hull_Manager
{
	public IVP_BOOL are_events_in_hull()
	{
		if (sorted_synapses.find_min_value() - hull_value_next_psi < 0.0f)
		{
			return IVP_TRUE;
		}
		else
		{
			return IVP_FALSE;
		}
	}

	public void check_hull_synapses()
	{

		IVP_FLOAT syn_val;
		int maxcnt = 100;
		while ((syn_val = sorted_synapses.find_min_value() - hull_value_next_psi) < 0.0f)
		{
			IVP_Listener_Hull syn = (IVP_Listener_Hull)sorted_synapses.find_min_elem();
			syn.hull_limit_exceeded_event(this, syn_val);
			if (maxcnt-- < 0) break;
		}
	}

	public void increase_hull_by_x(IVP_Time t_now, IVP_FLOAT delta_time, IVP_FLOAT gradient_, IVP_FLOAT center_gradient_)
	{
		IVP_FLOAT dt = t_now - last_vpsi_time;
		hull_value_last_vpsi += gradient * dt;
		hull_center_value_last_vpsi += center_gradient * dt;
		last_vpsi_time = t_now;
		gradient = gradient_ * IVP_HULL_MANAGER_GRADIENT_FACTOR;
		center_gradient = center_gradient_;

		IVP_FLOAT delta = delta_time * gradient;
		hull_value_next_psi = hull_value_last_vpsi + delta;
	}
}
