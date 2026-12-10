
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public partial class IVP_Hull_Manager_Base
{
	public IVP_Hull_Manager_Base()
	{
		sorted_synapses = new IVP_U_Min_List(8);
		gradient = center_gradient = 0.0f;
		hull_value_last_vpsi = 0.0f;
		hull_center_value_last_vpsi = 0.0f;
		hull_value_next_psi = 0.0f;
		time_of_next_reset = 0;
	}
}

public partial class IVP_Hull_Manager
{
	public void delete_hull_manager()
	{
		while (sorted_synapses.has_elements() != IVP_FALSE)
		{
			IVP_Listener_Hull syn = (IVP_Listener_Hull)sorted_synapses.find_min_elem();
			syn.hull_manager_is_going_to_be_deleted_event((IVP_Hull_Manager)this);
		}
	}

	private void reset_times()
	{
		IVP_FLOAT mt = -hull_value_last_vpsi;
		IVP_FLOAT mc = -hull_center_value_last_vpsi;
		IVP_U_Min_List_Enumerator mle = new IVP_U_Min_List_Enumerator(sorted_synapses);

		for (; ; )
		{
			ref IVP_U_Min_List_Element el = ref mle.get_next_element_header();
			if (Unsafe.IsNullRef(ref el)) break;
			IVP_Listener_Hull lh = (IVP_Listener_Hull)el.element;
			el.value += mt;
			lh.hull_manager_is_reset(mt, mc);
		}
		sorted_synapses.min_value += mt;
		hull_value_last_vpsi = 0.0f;
		hull_center_value_last_vpsi = 0.0f;
		hull_value_next_psi += mt;
	}
}

public partial class IVP_Listener_Hull
{
	public virtual void hull_manager_is_reset(IVP_FLOAT dt, IVP_FLOAT center_dt)
	{
		;
	}
}
