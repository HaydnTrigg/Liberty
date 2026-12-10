namespace Liberty.Physics;

public partial class IVP_Universe_Manager_Settings
{
	public int num_objects_in_environment_threshold_0;
	public int check_objects_per_second_threshold_0;

	public int num_objects_in_environment_threshold_1;
	public int check_objects_per_second_threshold_1;
}

public interface IVP_Universe_Manager
{
	void ensure_objects_in_environment(IVP_Real_Object @object, ref IVP_U_Float_Point sphere_center, IVP_DOUBLE sphere_radius);
	void object_no_longer_needed(IVP_Real_Object @object);
	void event_object_deleted(IVP_Real_Object @object);

	IVP_Universe_Manager_Settings provide_universe_settings();
}
