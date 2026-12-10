
namespace Liberty.Physics;

public partial class IVP_Cluster_Manager
{
	public IVP_Cluster get_root_cluster()
	{
		return root_cluster;
	}

	public IVP_Cluster_Manager(IVP_Environment env)
	{
		root_cluster = new IVP_Cluster(env);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		root_cluster.Delete(); root_cluster = null;
	}
}

public partial class IVP_Core
{
	public IVP_BOOL revive_simulation_core()
	{
		IVP_Core core = this;

		for (int c = core.objects.len() - 1; c >= 0; c--)
		{
			IVP_Real_Object r_obj = core.objects.element_at(c);
			r_obj.set_movement_state(IVP_MT_MOVING);
		}

		core.init_core_for_simulation();
		IVP_Event_Sim es = new IVP_Event_Sim(environment, environment.get_next_PSI_time() - environment.get_current_time());
		core.calc_next_PSI_matrix_zero_speed(es);

		IVP_BOOL fs_was_grown = core.grow_friction_system();

		for (int d = core.objects.len() - 1; d >= 0; d--)
		{
			IVP_Real_Object r_obj = core.objects.element_at(d);
			{
				IVP_Event_Object event_revived = new IVP_Event_Object();
				event_revived.real_object = r_obj;
				core.environment.fire_event_object_revived(event_revived);
			}
		}

		return fs_was_grown;
	}

	public void fire_event_object_frozen()
	{
		for (int i = this.objects.len() - 1; i >= 0; i--)
		{
			IVP_Real_Object real_object = this.objects.element_at(i);

			{
				IVP_Event_Object event_frozen = new IVP_Event_Object();
				event_frozen.real_object = real_object;
				this.environment.fire_event_object_frozen(event_frozen);
			}
		}
	}

	public void freeze_simulation_core()
	{
		IVP_Core r_core = this;
		r_core.stop_physical_movement();

		fire_event_object_frozen();
	}
}

public partial class IVP_Friction_System
{
	public IVP_Friction_System(IVP_Environment env)
	{
		l_environment = env;
		union_find_necessary = IVP_FALSE;
		first_friction_dist = null;
		friction_obj_number = 0;
		friction_dist_number = 0;

		static_fs_handle.l_friction_system = this;
		energy_fs_handle.l_friction_system = this;
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{

	}

	public void fs_recalc_all_contact_points()
	{
		for (int i = fr_pairs_of_objs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair my_pair = fr_pairs_of_objs.element_at(i);
			IVP_FLOAT energy_diff_sum = 0.0f;

			for (int j = my_pair.fr_dists.len() - 1; j >= 0; j--)
			{
				IVP_Contact_Point fr_mindist = my_pair.fr_dists.element_at(j);
				IVP_FLOAT old_gap_len = fr_mindist.get_gap_length();
				fr_mindist.recalc_friction_s_vals();
				IVP_FLOAT gap_diff = old_gap_len - fr_mindist.get_gap_length();
				energy_diff_sum += fr_mindist.now_friction_pressure * gap_diff;
			}
			if (energy_diff_sum > 0.0f)
			{
				my_pair.integrated_anti_energy += energy_diff_sum;
			}
		}
	}

	public IVP_BOOL dist_removed_update_pair_info(IVP_Contact_Point old_dist)
	{
		{
			IVP_Friction_Core_Pair my_pair_info;
			IVP_Core core0, core1;
			core0 = old_dist.get_synapse(0).l_obj.physical_core;
			core1 = old_dist.get_synapse(1).l_obj.physical_core;
			my_pair_info = this.get_pair_info_for_objs(core0, core1);
			if (my_pair_info == null)
			{
				throw ivp_fatal_error();
			}

			my_pair_info.del_fr_dist_obj_pairs(old_dist);
			if (my_pair_info.number_of_pair_dists() == 0)
			{
				this.del_fr_pair(my_pair_info);
				return IVP_TRUE;
			}
			else
			{
				return IVP_FALSE;
			}
		}
	}

	public void remove_dist_from_system(IVP_Contact_Point old_dist)
	{
		{
			IVP_Contact_Point previous = old_dist.prev_dist_in_friction;
			IVP_Contact_Point following = old_dist.next_dist_in_friction;
			if (following != null)
			{
				following.prev_dist_in_friction = previous;
			}
			if (previous != null)
			{
				previous.next_dist_in_friction = following;
			}
			else
			{
				this.first_friction_dist = following;
			}
		}
		friction_dist_number--;
	}

	public void dist_added_update_pair_info(IVP_Contact_Point new_dist)
	{
		{
			IVP_Friction_Core_Pair my_pair_info;
			IVP_Core core0, core1;
			core0 = new_dist.get_synapse(0).l_obj.physical_core;
			core1 = new_dist.get_synapse(1).l_obj.physical_core;
			my_pair_info = this.get_pair_info_for_objs(core0, core1);
			if (my_pair_info != null)
			{
				;
			}
			else
			{
				my_pair_info = new IVP_Friction_Core_Pair();
				my_pair_info.objs[0] = core0;
				my_pair_info.objs[1] = core1;
				this.add_fr_pair(my_pair_info);
			}
			my_pair_info.add_fr_dist_obj_pairs(new_dist);
		}
	}

	public void add_dist_to_system(IVP_Contact_Point new_dist)
	{
		new_dist.l_friction_system = this;
		{
			IVP_Contact_Point first = this.first_friction_dist;
			new_dist.prev_dist_in_friction = null;
			new_dist.next_dist_in_friction = first;
			this.first_friction_dist = new_dist;
			if (first != null)
			{
				first.prev_dist_in_friction = new_dist;
			}
		}

		friction_dist_number++;

	}

	public void add_core_to_system(IVP_Core new_obj)
	{
		cores_of_friction_system.add(new_obj);
		if (new_obj.physical_unmoveable == IVP_FALSE)
		{
			moveable_cores_of_friction_system.add(new_obj);
			new_obj.add_core_controller(static_fs_handle);
			new_obj.add_core_controller(this);
			new_obj.add_core_controller(energy_fs_handle);
		}

		friction_obj_number++;
	}

	public void remove_core_from_system(IVP_Core old_obj)
	{
		if (old_obj.physical_unmoveable == IVP_FALSE)
		{
			moveable_cores_of_friction_system.remove(old_obj);
			old_obj.rem_core_controller(this.energy_fs_handle);
			old_obj.rem_core_controller(this);
			old_obj.rem_core_controller(static_fs_handle);
		}
		cores_of_friction_system.remove(old_obj);

		friction_obj_number--;
	}
}

public partial class IVP_Environment
{
	internal void remove_revive_core(IVP_Core c)
	{
		int index = this.core_revive_list.index_of(c);
		if (index >= 0)
		{
			this.core_revive_list.remove_at(index);
			c.is_in_wakeup_vec = IVP_FALSE;
		}
	}

	internal void add_revive_core(IVP_Core c)
	{
		if (c.is_in_wakeup_vec == IVP_TRUE)
		{
			return;
		}

		core_revive_list.add(c);
		c.is_in_wakeup_vec = IVP_TRUE;
	}

	internal void revive_cores_PSI()
	{
		for (int i = core_revive_list.len() - 1; i >= 0; i--)
		{
			IVP_Core my_core = core_revive_list.element_at(i);
			my_core.ensure_core_to_be_in_simulation();
			my_core.is_in_wakeup_vec = IVP_FALSE;
		}
		core_revive_list.clear();
	}
}
