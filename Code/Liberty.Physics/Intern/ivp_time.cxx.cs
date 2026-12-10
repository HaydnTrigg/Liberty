
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public partial class IVP_Event_Manager_Standard
{
	public override void simulate_time_events(IVP_Time_Manager tman, IVP_Environment env, IVP_Time time)
	{
		IVP_FLOAT event_time;
		while ((event_time = tman.min_hash.find_min_value()) < time - tman.base_time)
		{
			IVP_Time_Event @event = (IVP_Time_Event)tman.min_hash.find_min_elem();
			tman.min_hash.remove_minlist_elem((uint)@event.index);
			@event.index = IVP_U_MINLIST_UNUSED;
			tman.last_time = event_time;
			tman.env_set_current_time(env, tman.base_time + event_time);
			@event.simulate_time_event(env);
			if (tman.event_manager.mode == 1)
			{
				break;
			}
		}
		tman.env_set_current_time(env, time);
	}
}

public partial class IVP_Event_Manager
{
	public virtual void simulate_variable_time_step(IVP_Time_Manager tman, IVP_Environment env, IVP_Time_Event_PSI psi_event, IVP_FLOAT delta)
	{
		int psi_counter = 0;
		while (true)
		{
			IVP_FLOAT event_time = tman.min_hash.find_min_value();
			IVP_Time_Event @event = (IVP_Time_Event)tman.min_hash.find_min_elem();

			tman.env_set_current_time(env, tman.base_time + event_time);

			if (@event == psi_event)
			{
				psi_counter++;
				if (psi_counter == 2)
				{
					break;
				}
				env.set_delta_PSI_time(delta);
			}
			tman.last_time = event_time;
			tman.min_hash.remove_minlist_elem((uint)@event.index);
			@event.index = IVP_U_MINLIST_UNUSED;

			@event.simulate_time_event(env);
		}
	}
}

public partial class IVP_Time_Manager
{
	public IVP_Time_Manager()
	{
		event_manager = new IVP_Event_Manager_Standard();
		event_manager.mode = 0;
		this.min_hash = new IVP_U_Min_List(16);
		this.psi_event = new IVP_Time_Event_PSI();

		this.insert_event(psi_event, 0.0f);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		IVP_Time_Event @event;
		while (min_hash.has_elements() != IVP_FALSE)
		{
			@event = get_next_event();
		}
		this.event_manager = null;
		this.min_hash = null;
	}

	public void insert_event(IVP_Time_Event @event, IVP_Time time)
	{
		IVP_FLOAT event_time = time - base_time;
		@event.index = (int)this.min_hash.add(@event, event_time);
	}

	public void remove_event(IVP_Time_Event @event)
	{
		this.min_hash.remove_minlist_elem((uint)@event.index);
	}

	private IVP_Time_Event get_next_event()
	{
		if (min_hash.has_elements() != IVP_FALSE)
		{
			IVP_Time_Event @event = (IVP_Time_Event)this.min_hash.find_min_elem();
			this.min_hash.remove_minlist_elem((uint)@event.index);
			return @event;
		}
		return null;
	}

	public void simulate_variable_time_step(IVP_Environment env, IVP_FLOAT delta_time)
	{
		if (delta_time < IVP_MIN_DELTA_PSI_TIME)
		{
			delta_time = IVP_MIN_DELTA_PSI_TIME;
		}

		if (delta_time > IVP_MAX_DELTA_PSI_TIME)
		{
			delta_time = IVP_MAX_DELTA_PSI_TIME;
		}

		event_manager.simulate_variable_time_step(this, env, psi_event, delta_time);
	}

	public void env_set_current_time(IVP_Environment env, IVP_Time time)
	{
		env.set_current_time(time);
	}
}

public partial class IVP_Time_Event_PSI
{
	public override void simulate_time_event(IVP_Environment env)
	{
		IVP_Time_Manager tm = env.get_time_manager();
		IVP_DOUBLE delta_psi_time = env.get_delta_PSI_time();
		env.time_of_last_psi = env.get_current_time();
		env.time_of_next_psi = env.time_of_last_psi + delta_psi_time;
		IVP_FLOAT event_time = env.time_of_last_psi.get_time();
		{
			IVP_U_Min_List_Enumerator enumerator = new IVP_U_Min_List_Enumerator(tm.min_hash);
			while (true)
			{
				ref IVP_U_Min_List_Element h = ref enumerator.get_next_element_header();
				if (Unsafe.IsNullRef(ref h)) break;
				h.value -= event_time;
			}
			tm.min_hash.min_value -= event_time;
		}
		tm.base_time = env.time_of_last_psi;
		tm.last_time = 0.0f;
		env.simulate_psi(env.time_of_last_psi);
		env.time_manager.insert_event(this, env.time_of_next_psi);
	}
}
