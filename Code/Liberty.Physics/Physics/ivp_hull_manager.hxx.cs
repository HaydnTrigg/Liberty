global using static Liberty.Physics.ivp_hull_manager;

namespace Liberty.Physics;

public static partial class ivp_hull_manager
{
	public const float IVP_MAX_TIME_WITHOUT_RESET = 10.0f;
	public const float IVP_HULL_MANAGER_GRADIENT_FACTOR = 1.00001f;
}

public partial class IVP_Hull_Manager : IVP_Hull_Manager_Base
{
	public IVP_FLOAT get_current_hull_time() { return hull_value_last_vpsi; }
	public IVP_FLOAT get_current_center_hull_time() { return hull_center_value_last_vpsi; }
	public IVP_U_Min_List get_sorted_synapses() { return sorted_synapses; }

	public void check_for_reset()
	{
		if (last_vpsi_time.get_seconds() > time_of_next_reset)
		{
			reset_times();
			time_of_next_reset = ToInt(last_vpsi_time.get_seconds() + IVP_MAX_TIME_WITHOUT_RESET);
		}
	}

	public IVP_FLOAT insert_synapse(IVP_Listener_Hull syn, IVP_Time t_now, IVP_DOUBLE delta_valid_hull_time)
	{
		IVP_FLOAT dt = t_now - last_vpsi_time;
		IVP_FLOAT val = hull_value_last_vpsi + gradient * dt;
		syn.minlist_index = sorted_synapses.add(syn, val + delta_valid_hull_time);
		return (hull_value_last_vpsi - hull_center_value_last_vpsi) + (gradient - center_gradient) * dt;
	}

	public IVP_FLOAT insert_lazy_synapse(IVP_Listener_Hull syn, IVP_Time t_now, IVP_DOUBLE delta_valid_hull_time)
	{
		IVP_FLOAT val = hull_value_next_psi;
		syn.minlist_index = sorted_synapses.add(syn, val + delta_valid_hull_time);
		return hull_center_value_last_vpsi;
	}

	public void remove_synapse(IVP_Listener_Hull syn)
	{
		sorted_synapses.remove_minlist_elem(syn.minlist_index);
	}

	public void update_synapse(IVP_Listener_Hull syn, IVP_Time t_now, IVP_DOUBLE delta_valid_hull_time)
	{
		sorted_synapses.remove_minlist_elem(syn.minlist_index);
		IVP_FLOAT dt = t_now - this.last_vpsi_time;
		IVP_FLOAT val = hull_value_last_vpsi + gradient * dt;
		syn.minlist_index = sorted_synapses.add(syn, val + delta_valid_hull_time);
	}

	public void update_lazy_synapse(IVP_Listener_Hull syn, IVP_Time t_now, IVP_DOUBLE delta_valid_hull_time)
	{
		sorted_synapses.remove_minlist_elem(syn.minlist_index);
		IVP_FLOAT val = hull_value_next_psi;
		syn.minlist_index = sorted_synapses.add(syn, val + delta_valid_hull_time);
	}

	public IVP_FLOAT get_angular_hull_time(IVP_Time current_time)
	{
		return (current_time - last_vpsi_time) * (gradient - center_gradient) + (hull_value_last_vpsi - hull_center_value_last_vpsi);
	}

	public void init_hull_for_simulation()
	{
	}

	public void exit_hull_for_simulation(IVP_Time t_now)
	{
		hull_value_last_vpsi += gradient * (t_now - last_vpsi_time);
		hull_center_value_last_vpsi += center_gradient * (t_now - last_vpsi_time);
		gradient = 0.0f;
		center_gradient = 0.0f;
		reset_times();
	}

	public void jump_add_hull(IVP_FLOAT delta_x, IVP_FLOAT delta_center_x)
	{
		hull_value_last_vpsi = hull_value_next_psi = hull_value_next_psi + delta_x;
		hull_center_value_last_vpsi += delta_center_x;
		gradient = 0.0f;
		center_gradient = 0.0f;
	}

	internal IVP_Hull_Manager() { }
}
