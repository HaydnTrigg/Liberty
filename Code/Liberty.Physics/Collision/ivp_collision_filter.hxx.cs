namespace Liberty.Physics;

public interface IVP_Collision_Filter
{
	IVP_BOOL check_objects_for_collision_detection(IVP_Real_Object object0, IVP_Real_Object object1);
	void environment_will_be_deleted(IVP_Environment environment);
}

public partial class IVP_Collision_Filter_Coll_Group_Ident : IVP_Collision_Filter
{
	private IVP_BOOL delete_on_env_delete;

}
