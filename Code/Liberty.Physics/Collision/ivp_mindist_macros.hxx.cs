namespace Liberty.Physics;

public unsafe partial class IVP_Synapse_Real
{
	protected internal void remove_exact_synapse_from_object()
	{
		if (next != null) next.prev = prev;
		if (prev != null)
		{
			prev.next = next;
		}
		else
		{
			l_obj.exact_synapses = get_next();
		}
	}

	protected internal void insert_exact_synapse_in_object()
	{
		this.next = l_obj.exact_synapses;
		if (this.next != null)
		{
			this.next.prev = this;
		}
		this.prev = null;
		l_obj.exact_synapses = this;
	}

	protected internal void remove_invalid_synapse_from_object()
	{
		if (next != null) next.prev = prev;
		if (prev != null)
		{
			prev.next = next;
		}
		else
		{
			l_obj.invalid_synapses = get_next();
		}
	}

	protected internal void insert_invalid_synapse_in_object()
	{
		this.next = l_obj.invalid_synapses;
		if (this.next != null)
		{
			this.next.prev = this;
		}
		this.prev = null;
		l_obj.invalid_synapses = this;
	}

	public IVP_DOUBLE insert_in_hull_manager(IVP_DOUBLE rel_hull_time)
	{
		IVP_Time time = l_obj.get_environment().get_current_time();
		return l_obj.to_real().get_hull_manager().insert_synapse(this, time, rel_hull_time);
	}

	public IVP_DOUBLE insert_lazy_in_hull_manager(IVP_DOUBLE rel_hull_time)
	{
		IVP_Time time = l_obj.get_environment().get_current_time();
		return l_obj.to_real().get_hull_manager().insert_lazy_synapse(this, time, rel_hull_time);
	}
}
