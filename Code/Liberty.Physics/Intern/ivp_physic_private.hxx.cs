global using static Liberty.Physics.ivp_physic_private;

namespace Liberty.Physics;

public static partial class ivp_physic_private
{
	public const int IVP_DEBRIS_DELAY_NUM = 10;
}

public partial class IVP_Cluster_Manager
{
	private IVP_Cluster root_cluster;
	private IVP_Environment environment;

	private IVP_Object_Callback_Table_Hash obj_callback_hash;
	private IVP_Collision_Callback_Table_Hash collision_callback_hash;

	private IVP_Real_Object an_object_to_be_checked;

	private int number_of_real_objects;
}

public class IVP_Vector_of_Hull_Managers_1 : IVP_U_Vector<IVP_Hull_Manager_Base>
{
	public IVP_Vector_of_Hull_Managers_1() : base(1, true) { }
}
