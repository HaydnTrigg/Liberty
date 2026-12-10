
namespace Liberty.Physics;

public partial class IVP_Collision_Callback_Table_Hash
{
	protected internal int object_to_index(IVP_Real_Object real_object)
	{
		int serial = real_object.ivp_serial;
		return hash_index(serial);
	}

	protected override IVP_BOOL compare(object elem0, object elem1)
	{
		IVP_Collision_Callback_Table table0 = (IVP_Collision_Callback_Table)elem0;
		IVP_Collision_Callback_Table table1 = (IVP_Collision_Callback_Table)elem1;

		if (table0.real_object != table1.real_object) return (IVP_FALSE);

		return (IVP_TRUE);
	}
}
