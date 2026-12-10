namespace Liberty.Physics;

public partial class IVP_Template_Phantom
{
	public IVP_BOOL manage_intruding_objects;
	public IVP_BOOL manage_intruding_cores;
	public IVP_BOOL dont_check_for_unmoveables;
	public IVP_FLOAT exit_policy_extra_radius;
	public IVP_FLOAT exit_policy_extra_time;
	public IVP_BOOL full_collision;
}

public interface IVP_Listener_Phantom
{
	void mindist_entered_volume(IVP_Controller_Phantom controller, IVP_Mindist_Base mindist);
	void mindist_left_volume(IVP_Controller_Phantom controller, IVP_Mindist_Base mindist);
	void phantom_is_going_to_be_deleted_event(IVP_Controller_Phantom controller);
}

public partial class IVP_Controller_Phantom
{
	internal IVP_Real_Object @object;
	internal IVP_FLOAT exit_policy_extra_radius;
	internal IVP_U_Vector<IVP_Listener_Phantom> listeners = new IVP_U_Vector<IVP_Listener_Phantom>();
	internal IVP_U_Set_Active<IVP_Mindist_Base> set_of_mindists;
	internal IVP_U_Set_Active<IVP_Real_Object> set_of_objects;
	internal IVP_VHash_Store<int> mindist_object_counter;
	internal IVP_VHash_Store<int> mindist_core_counter;
	internal IVP_U_Set_Active<IVP_Core> set_of_cores;
	internal IVP_Time time_of_last_set_transformation;

	public IVP_U_Set_Active<IVP_Real_Object> get_intruding_objects() { return set_of_objects; }
	public IVP_U_Set_Active<IVP_Core> get_intruding_cores() { return set_of_cores; }
	public IVP_U_Set_Active<IVP_Mindist_Base> get_intruding_mindists() { return set_of_mindists; }
	public IVP_Real_Object get_object() { return @object; }

	public IVP_BOOL full_collision;
}
