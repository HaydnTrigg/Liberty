global using static Liberty.Physics.ivp_mindist_intern;
global using static Liberty.Physics.IVP_MRC_TYPE;
global using static Liberty.Physics.IVP_MINDIST_EVENT_HINT;
global using static Liberty.Physics.IVP_MINDIST_RECURSIVE_TYPES;

using System;

namespace Liberty.Physics;

public static partial class ivp_mindist_intern
{
	public const int IVP_MAX_MINIMIZE_BEFORE_HASH_CHECK = 20;
	public const int IVP_MAX_PIERCINGS = 2;
	public const int IVP_LOOP_HASH_SIZE = 20;
	public const int IVP_MAX_PIERCE_CNT = 0xFFFE;
	public const float IVP_MIN_TERMINATION_QDLEN = 1E-3f;
	public const float IVP_MIN_TERMINATION_QDLEN_EPS = 1E-6f;
	public const int IVP_MAX_STEPS_FOR_COLLDIST_DECREASE = 64;

	public static IVP_Mindist_Settings ivp_mindist_settings = new IVP_Mindist_Settings();
}

public partial class IVP_Mindist_Settings
{
	public IVP_FLOAT real_coll_dist;
	public IVP_FLOAT min_coll_dists;
	public IVP_FLOAT[] coll_dists = new IVP_FLOAT[IVP_MAX_STEPS_FOR_COLLDIST_DECREASE];

	public IVP_FLOAT minimum_friction_dist;
	public IVP_FLOAT friction_dist;
	public IVP_FLOAT keeper_dist;
	public IVP_FLOAT speed_after_keeper_dist;
	public IVP_FLOAT distance_keepers_safety;
	public IVP_FLOAT max_distance_for_friction;
	public IVP_FLOAT max_distance_for_impact_system;

	public IVP_FLOAT mindist_change_force_dist;
	public IVP_FLOAT min_vertical_speed_at_collision;

	public int max_spawned_mindist_count;

	public IVP_DOUBLE event_queue_min_delta_time_base;

}

public partial class IVP_Collision_Delegator_Root_Mindist : IVP_Collision_Delegator_Root
{
}

public partial class IVP_Synapse_OO : IVP_Listener_Hull
{
	internal IVP_Real_Object @object;
	internal IVP_OO_Watcher watcher;

	internal IVP_Synapse_OO() {; }

	public void Delete() => Destruct();

	public override IVP_HULL_ELEM_TYPE get_type() { return IVP_HULL_ELEM_OO_WATCHER; }
}

public partial class IVP_OO_Watcher : IVP_Collision, IVP_Collision_Delegator
{
	private readonly IVP_Synapse_OO[] synapses = { new IVP_Synapse_OO(), new IVP_Synapse_OO() };
	private readonly IVP_U_FVector<IVP_Collision> mindists = new IVP_U_FVector<IVP_Collision>();

	protected IVP_Synapse_OO get_synapse(int i) { return synapses[i]; }

}

public unsafe partial class IVP_Synapse_Real : IVP_Synapse
{

	public void update_synapse(IVP_Compact_Edge* e, IVP_SYNAPSE_POLYGON_STATUS s)
	{
		edge = e;
		status = (short)s;
	}

	internal IVP_Synapse_Real() { }

	protected internal void init_synapse(IVP_Mindist min, IVP_Real_Object object_to_link, IVP_Compact_Edge* e, IVP_SYNAPSE_POLYGON_STATUS s)
	{
		base.init_synapse_real((IVP_Mindist_Base)min, object_to_link);
		update_synapse(e, s);
	}

	public IVP_Core get_core() { return l_obj.physical_core; }
	public IVP_Hull_Manager get_hull_manager() { return get_object().get_hull_manager(); }
	public IVP_Synapse_Real get_next() { return (IVP_Synapse_Real)next; }
	public IVP_Synapse_Real get_prev() { return (IVP_Synapse_Real)prev; }
	public IVP_Mindist get_mindist() { return (IVP_Mindist)get_synapse_mindist(); }
}

public enum IVP_MRC_TYPE
{
	IVP_MRC_UNINITIALIZED = 0,
	IVP_MRC_OK = 1,
	IVP_MRC_ENDLESS_LOOP = 2,
	IVP_MRC_BACKSIDE = 3,
	IVP_MRC_ALREADY_CALCULATED = 4,
	IVP_MRC_ILLEGAL = 5,
}

public enum IVP_MINDIST_EVENT_HINT
{
	IVP_EH_NOW,
	IVP_EH_SMALL_DELAY,
	IVP_EH_BIG_DELAY,
}

public unsafe partial class IVP_Mindist : IVP_Mindist_Base
{
	protected internal IVP_Time_CODE recalc_time_stamp;

	public IVP_Mindist next;
	public IVP_Mindist prev;
	public IVP_Compact_Edge* last_visited_triangle;

	public IVP_Synapse_Real get_synapse(int i) { return (IVP_Synapse_Real)synapse[i]; }
	public IVP_Synapse_Real get_sorted_synapse(int i) { return (IVP_Synapse_Real)synapse[synapse_sort_flag ^ i]; }
	public IVP_DOUBLE get_coll_dist() { return ivp_mindist_settings.coll_dists[coll_dist_selector]; }

	public virtual IVP_BOOL is_recursive() { return IVP_FALSE; }

	public IVP_Environment get_environment() { return get_synapse(0).get_object().get_environment(); }

}

public enum IVP_MINDIST_RECURSIVE_TYPES
{
	IVP_MR_NORMAL = -1,
	IVP_MR_FIRST_SYNAPSE_RECURSIVE = 0,
	IVP_MR_SECOND_SYNAPSE_RECURSIVE = 1,
}

public partial class IVP_Mindist_Recursive : IVP_Mindist, IVP_Collision_Delegator
{
	public IVP_MINDIST_RECURSIVE_TYPES recursive_status;
	public IVP_U_FVector<IVP_Collision> mindists = new IVP_U_FVector<IVP_Collision>();
	public int spawned_mindist_count;
	public override IVP_BOOL is_recursive() { return IVP_TRUE; }

}

public partial class IVP_Mindist_Manager
{
	internal IVP_BOOL scanning_universe;

	public IVP_Environment environment;
	public IVP_Mindist exact_mindists;
	public IVP_U_Vector<IVP_Mindist> wheel_look_ahead_mindists = new IVP_U_Vector<IVP_Mindist>();
	public IVP_Mindist invalid_mindists;

	public void Delete() => Destruct();

}
