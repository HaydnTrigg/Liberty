global using static Liberty.Physics.ivu_active_value;

namespace Liberty.Physics;

public static class ivu_active_value
{
	public const int IVP_U_MOD_NAME_HASH_SIZE = 16;

	public const string IVP_ACTIVE_FLOAT_CURRENT_TIME_NAME = "current_time";
}

public partial class IVP_U_Active_Value_Manager
{
	private IVP_BOOL delete_on_env_delete;

	private IVP_Active_Value_Hash floats_name_hash;
	private IVP_Active_Value_Hash ints_name_hash;
	private IVP_U_Vector<IVP_U_Active_Float_Delayed> delayed_active_floats = new IVP_U_Vector<IVP_U_Active_Float_Delayed>();
	private IVP_U_Vector<IVP_U_Active_Int_Delayed> delayed_active_ints = new IVP_U_Vector<IVP_U_Active_Int_Delayed>();

	private IVP_U_Active_Terminal_Double mod_current_time;
	private IVP_U_Active_Value search_active_value;

	public virtual void environment_will_be_deleted(IVP_Environment env)
	{
		if (delete_on_env_delete != IVP_FALSE)
		{
			this.Delete();
		}
	}
}

public interface IVP_U_Active_Float_Listener
{
	void active_float_changed(IVP_U_Active_Float calling_active_IVP_FLOAT);
}

public interface IVP_U_Active_Int_Listener
{
	void active_int_changed(IVP_U_Active_Int calling_active_int);
}

public interface IVP_U_Active_Int_Delayed
{
	void update_int();
}

public interface IVP_U_Active_Float_Delayed
{
	void update_float();
}

public partial class IVP_U_Active_Value
{
	internal string name;
	protected int reference_count;

	public void add_reference() { reference_count++; }

	public void remove_reference()
	{
		reference_count--;
		if (reference_count == 0)
		{
		}
	}

	public string get_name() { return name; }
}

public abstract partial class IVP_U_Active_Float : IVP_U_Active_Value
{
	private IVP_U_Vector<IVP_U_Active_Float_Listener> derived_mods = new IVP_U_Vector<IVP_U_Active_Float_Listener>();

	internal IVP_U_Active_Value_Manager l_mod_manager;

	public int last_update;
	public IVP_DOUBLE double_value;

	public static int change_meter = -1;

	public IVP_DOUBLE give_double_value() { return double_value; }
	public IVP_FLOAT get_float_value() { return (IVP_FLOAT)double_value; }

	public abstract int print();
}

public abstract partial class IVP_U_Active_Int : IVP_U_Active_Value
{
	private IVP_U_Vector<IVP_U_Active_Int_Listener> derived_mods = new IVP_U_Vector<IVP_U_Active_Int_Listener>();

	internal IVP_U_Active_Value_Manager l_mod_manager;

	public int last_update;
	public int int_value;

	public int give_int_value() { return int_value; }

	public abstract int print();
}

public partial class IVP_U_Active_Terminal_Double : IVP_U_Active_Float, IVP_U_Active_Float_Delayed
{
	private IVP_DOUBLE old_value;
}

public partial class IVP_U_Active_Terminal_Int : IVP_U_Active_Int, IVP_U_Active_Int_Delayed
{
	private int old_value;
}
