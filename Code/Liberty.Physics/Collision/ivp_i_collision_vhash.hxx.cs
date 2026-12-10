namespace Liberty.Physics;

public partial class IVP_Collision_Callback_Table
{
	public IVP_Real_Object real_object;
	public IVP_U_Vector<IVP_Listener_Collision> listeners = new IVP_U_Vector<IVP_Listener_Collision>();
}

public partial class IVP_Collision_Callback_Table_Hash : IVP_VHash
{

	public void add_table(IVP_Collision_Callback_Table table)
	{
		add_elem(table, object_to_index(table.real_object));
	}

	public IVP_Collision_Callback_Table remove_table(IVP_Real_Object real_object)
	{
		IVP_Collision_Callback_Table table = new IVP_Collision_Callback_Table();
		table.real_object = real_object;
		return (IVP_Collision_Callback_Table)remove_elem(table, (uint)object_to_index(real_object));
	}

	public IVP_Collision_Callback_Table find_table(IVP_Real_Object real_object)
	{
		IVP_Collision_Callback_Table table = new IVP_Collision_Callback_Table();
		table.real_object = real_object;
		return (IVP_Collision_Callback_Table)find_elem(table, (uint)object_to_index(real_object));
	}

	public IVP_Collision_Callback_Table_Hash(int init_size) : base(init_size) {; }
}
