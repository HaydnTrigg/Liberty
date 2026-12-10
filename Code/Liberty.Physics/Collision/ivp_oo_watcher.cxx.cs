
using System;

namespace Liberty.Physics;

public partial class IVP_Synapse_OO
{
	public override void hull_limit_exceeded_event(IVP_Hull_Manager hull_manager, IVP_HTIME hull_intrusion_value)
	{
		watcher.hull_limit_exceeded_event();
	}

	public override void hull_manager_is_going_to_be_deleted_event(IVP_Hull_Manager hull_manager)
	{
		watcher.hull_manager_is_going_to_be_deleted_event();
	}

	protected virtual void Destruct()
	{
		@object.get_hull_manager().remove_synapse(this);
	}

	internal void init_synapse_oo(IVP_OO_Watcher w, IVP_Real_Object obj)
	{
		IVP_Hull_Manager hull_manager = obj.get_hull_manager();
		@object = obj;
		hull_manager.insert_synapse(this, obj.get_environment().get_current_time(), P_FLOAT_MAX);
		watcher = w;
	}
}

public unsafe partial class IVP_OO_Watcher
{
	public void hull_limit_exceeded_event()
	{
		IVP_Real_Object obj0 = get_synapse(0).@object;
		IVP_Real_Object obj1 = get_synapse(1).@object;

		IVP_DOUBLE dist0 = 0, dist1 = 0;
		IVP_Environment env = obj0.get_environment();
		env.get_statistic_manager().range_intra_exceeded++;
		env.get_range_manager().get_coll_range_intra_objects(obj0, obj1, ref dist0, ref dist1);

		IVP_Mindist_Manager.create_exact_mindists(obj0, obj1, dist0 + dist1, mindists, null, null, null, null, this);
		IVP_Time t_now = env.get_current_time();
		obj0.get_hull_manager().update_synapse(get_synapse(0), t_now, dist0);
		obj1.get_hull_manager().update_synapse(get_synapse(1), t_now, dist1);
	}

	public void hull_manager_is_going_to_be_deleted_event()
	{
		Delete();
	}

	public IVP_OO_Watcher(IVP_Collision_Delegator del, IVP_Real_Object obj0, IVP_Real_Object obj1) : base(del)
	{
		mindists = new IVP_U_FVector<IVP_Collision>(8);
		get_synapse(0).init_synapse_oo(this, obj0);
		get_synapse(1).init_synapse_oo(this, obj1);
		hull_limit_exceeded_event();
	}

	protected override void Destruct()
	{
		for (int i = mindists.len() - 1; i >= 0; i--)
		{
			IVP_Collision ma = mindists.element_at(i);
			ma.Delete();
		}
		delegator.collision_is_going_to_be_deleted_event(this);
		synapses[1].Delete();
		synapses[0].Delete();
		base.Destruct();
	}

	public void collision_is_going_to_be_deleted_event(IVP_Collision c)
	{
		mindists.remove_allow_resort(c);
	}

	public override void get_objects(Span<IVP_Real_Object> objects_out)
	{
		objects_out[0] = get_synapse(0).@object;
		objects_out[1] = get_synapse(1).@object;
	}

	public override void get_ledges(IVP_Compact_Ledge** ledges_out)
	{
		ledges_out[0] = null;
		ledges_out[1] = null;
	}
}
