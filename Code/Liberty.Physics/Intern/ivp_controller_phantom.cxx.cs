
namespace Liberty.Physics;

public partial class IVP_Template_Phantom
{
	public IVP_Template_Phantom()
	{
		exit_policy_extra_radius = 0.5f;
		exit_policy_extra_time = 0.5f;
	}
}

public partial class IVP_Controller_Phantom
{
	public void add_listener_phantom(IVP_Listener_Phantom listener)
	{
		listeners.add(listener);
	}

	public void remove_listener_phantom(IVP_Listener_Phantom listener)
	{
		listeners.remove(listener);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		for (int i = listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Phantom l = listeners.element_at(i);
			l.phantom_is_going_to_be_deleted_event(this);
		}
		@object.controller_phantom = null;
		mindist_core_counter?.Delete(); mindist_core_counter = null;
		mindist_object_counter?.Delete(); mindist_object_counter = null;

		set_of_objects?.Delete(); set_of_objects = null;
		set_of_cores?.Delete(); set_of_cores = null;

		set_of_mindists.Delete();
	}

	internal void mindist_entered_volume(IVP_Mindist mindist)
	{
		set_of_mindists.add_element(mindist);

		if (set_of_objects != null)
		{
			IVP_Real_Object other_object;
			if (mindist.get_synapse(0).get_object() == @object)
			{
				other_object = mindist.get_synapse(1).get_object();
			}
			else
			{
				other_object = mindist.get_synapse(0).get_object();
			}
			int x = mindist_object_counter.find_elem(other_object);
			if (x != 0)
			{
				mindist_object_counter.change_elem(other_object, (x + 1));
			}
			else
			{
				mindist_object_counter.add_elem(other_object, 1);
				set_of_objects.add_element(other_object);
			}
		}
		if (set_of_cores != null)
		{
			IVP_Real_Object other_object;
			if (mindist.get_synapse(0).get_object() == @object)
			{
				other_object = mindist.get_synapse(1).get_object();
			}
			else
			{
				other_object = mindist.get_synapse(0).get_object();
			}
			IVP_Core other_core = other_object.get_core();
			int x = mindist_core_counter.find_elem(other_core);
			if (x != 0)
			{
				mindist_core_counter.change_elem(other_core, (x + 1));
			}
			else
			{
				mindist_core_counter.add_elem(other_core, 1);
				set_of_cores.add_element(other_core);
			}
		}

		for (int i = listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Phantom l = listeners.element_at(i);
			l.mindist_entered_volume(this, mindist);
		}
	}

	internal void mindist_left_volume(IVP_Mindist mindist)
	{
		set_of_mindists.remove_element(mindist);
		if (set_of_objects != null)
		{
			IVP_Real_Object other_object;
			if (mindist.get_synapse(0).get_object() == @object)
			{
				other_object = mindist.get_synapse(1).get_object();
			}
			else
			{
				other_object = mindist.get_synapse(0).get_object();
			}
			int x = mindist_object_counter.find_elem(other_object);
			if (x > 1)
			{
				mindist_object_counter.change_elem(other_object, (x - 1));
			}
			else
			{
				mindist_object_counter.remove_elem(other_object);
				set_of_objects.remove_element(other_object);
			}
		}
		if (set_of_cores != null)
		{
			IVP_Real_Object other_object;
			if (mindist.get_synapse(0).get_object() == @object)
			{
				other_object = mindist.get_synapse(1).get_object();
			}
			else
			{
				other_object = mindist.get_synapse(0).get_object();
			}
			IVP_Core other_core = other_object.get_core();
			int x = mindist_core_counter.find_elem(other_core);
			if (x > 1)
			{
				mindist_core_counter.change_elem(other_core, (x - 1));
			}
			else
			{
				mindist_core_counter.remove_elem(other_core);
				set_of_cores.remove_element(other_core);
			}
		}

		for (int i = listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Phantom l = listeners.element_at(i);
			l.mindist_left_volume(this, mindist);
		}
	}

	internal IVP_Controller_Phantom(IVP_Real_Object object_in, IVP_Template_Phantom templat)
	{
		set_of_mindists = new IVP_U_Set_Active<IVP_Mindist_Base>(16);

		@object = object_in;
		if (templat.manage_intruding_objects != IVP_FALSE)
		{
			set_of_objects = new IVP_U_Set_Active<IVP_Real_Object>(16);
			mindist_object_counter = new IVP_VHash_Store<int>(16);
		}
		else
		{
			set_of_objects = null;
			mindist_object_counter = null;
		}

		if (templat.manage_intruding_cores != IVP_FALSE)
		{
			set_of_cores = new IVP_U_Set_Active<IVP_Core>(16);
			mindist_core_counter = new IVP_VHash_Store<int>(16);
		}
		else
		{
			set_of_cores = null;
			mindist_core_counter = null;
		}

		if (templat.dont_check_for_unmoveables != IVP_FALSE)
		{
		}
		else
		{
			if (@object.get_movement_state() == IVP_MT_STATIC)
			{
				@object.set_movement_state(IVP_MT_STATIC_PHANTOM);
				@object.get_environment().get_mindist_manager().recheck_ov_element(@object);
			}
		}

		exit_policy_extra_radius = templat.exit_policy_extra_radius;
		full_collision = templat.full_collision;

		{
			IVP_Synapse_Real syn;
			for (syn = @object.invalid_synapses; syn != null; syn = syn.get_next())
			{
				IVP_Mindist mindist = syn.get_mindist();
				mindist.mindist_function = IVP_MF_PHANTOM;

				mindist_entered_volume(mindist);
				mindist.is_in_phantom_set = IVP_TRUE;
			}
		}

		{
			IVP_Synapse_Real syn;
			for (syn = @object.exact_synapses; syn != null; syn = syn.get_next())
			{
				IVP_Mindist mindist = syn.get_mindist();
				mindist.mindist_function = IVP_MF_PHANTOM;

				if (mindist.get_length() < 0.0f)
				{
					mindist_entered_volume(mindist);
					mindist.is_in_phantom_set = IVP_TRUE;
				}
				else
				{
					mindist.is_in_phantom_set = IVP_FALSE;
				}
			}
		}

		{
			IVP_Hull_Manager hm = @object.get_hull_manager();
			IVP_U_Min_List ss = hm.get_sorted_synapses();

			IVP_U_Min_List_Enumerator mindists = new IVP_U_Min_List_Enumerator(ss);
			IVP_Listener_Hull supers;
			while ((supers = (IVP_Listener_Hull)mindists.get_next_element()) != null)
			{
				if (supers.get_type() != IVP_HULL_ELEM_POLYGON) continue;
				IVP_Synapse_Real syn = (IVP_Synapse_Real)supers;

				IVP_Mindist md = syn.get_mindist();
				if (md.mindist_function == IVP_MF_COLLISION)
				{
					md.mindist_function = IVP_MF_PHANTOM;
				}
			}
		}
	}
}
