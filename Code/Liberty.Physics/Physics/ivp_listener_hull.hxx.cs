global using static Liberty.Physics.IVP_HULL_ELEM_TYPE;

namespace Liberty.Physics;

public enum IVP_HULL_ELEM_TYPE
{
	IVP_HULL_ELEM_POLYGON,
	IVP_HULL_ELEM_ANCHOR,
	IVP_HULL_ELEM_OO_WATCHER,
	IVP_HULL_ELEM_OO_CONNECTOR,
}

public abstract partial class IVP_Listener_Hull
{
	public abstract IVP_HULL_ELEM_TYPE get_type();
	public abstract void hull_limit_exceeded_event(IVP_Hull_Manager hm, IVP_HTIME hull_intrusion_value);
	public abstract void hull_manager_is_going_to_be_deleted_event(IVP_Hull_Manager hm);

	internal uint minlist_index;
}
