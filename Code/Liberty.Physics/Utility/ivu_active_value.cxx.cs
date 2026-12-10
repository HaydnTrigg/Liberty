using System;

namespace Liberty.Physics;

public partial class IVP_Active_Value_Hash
{
	protected override void Destruct()
	{
		for (int i = this.len() - 1; i >= 0; i--)
		{
			IVP_U_Active_Value av;
			av = (IVP_U_Active_Value)this.element_at(i);
			if (av != null)
			{
				av.remove_reference();
			}
		}
		base.Destruct();
	}

	protected int object_to_index(IVP_U_Active_Value av)
	{
		string name = av.get_name();
		Span<byte> bytes = stackalloc byte[name.Length];
		for (int i = 0; i < name.Length; i++) bytes[i] = (byte)name[i];
		return hash_index(bytes);
	}

	protected override IVP_BOOL compare(object elem0, object elem1)
	{
		IVP_U_Active_Value av0 = (IVP_U_Active_Value)elem0;
		IVP_U_Active_Value av1 = (IVP_U_Active_Value)elem1;

		string name0 = av0.get_name();
		string name1 = av1.get_name();
		if (p_strcmp(name0, name1) == 0) return IVP_TRUE;
		return IVP_FALSE;
	}
}

public partial class IVP_U_Active_Value_Manager
{
	public IVP_U_Active_Value_Manager(IVP_BOOL delete_on_env_delete_in)
	{
		delete_on_env_delete = delete_on_env_delete_in;
		this.floats_name_hash = new IVP_Active_Value_Hash(IVP_U_MOD_NAME_HASH_SIZE);
		this.ints_name_hash = new IVP_Active_Value_Hash(IVP_U_MOD_NAME_HASH_SIZE);
		this.search_active_value = new IVP_U_Active_Value(null);
		this.mod_current_time = null;
		this.init_active_values_generic();
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		this.floats_name_hash.Delete(); this.floats_name_hash = null;
		this.ints_name_hash.Delete(); this.ints_name_hash = null;
		this.search_active_value = null;
	}

	public virtual void init_active_values_generic()
	{
		IVP_U_Active_Terminal_Double mod_double_null = new IVP_U_Active_Terminal_Double("double_null", 0.0f);
		this.mod_current_time = new IVP_U_Active_Terminal_Double(IVP_ACTIVE_FLOAT_CURRENT_TIME_NAME, 0.0f);
		this.insert_active_float(mod_double_null);
		this.insert_active_float(mod_current_time);
	}

	public virtual void insert_active_float(IVP_U_Active_Float mod)
	{
		string name = mod.get_name();
		if (p_strlen(name) == 0)
		{
			IvpLog.Info("insert_active_float: tried to insert active_IVP_FLOAT without name!\n");
			return;
		}

		IVP_U_Active_Float found = (IVP_U_Active_Float)floats_name_hash.find_active_value(mod);
		if (found != null)
		{
			IvpLog.Info($"insert_active_float: name '{name}' already exists in name_hash!\n");
			return;
		}

		floats_name_hash.add_active_value(mod);
		mod.l_mod_manager = this;
	}

	public virtual void insert_active_int(IVP_U_Active_Int mod)
	{
		string name = mod.get_name();
		if (p_strlen(name) == 0)
		{
			IvpLog.Info("insert_active_int: tried to insert active_int without name!\n");
			return;
		}

		IVP_U_Active_Int found = (IVP_U_Active_Int)ints_name_hash.find_active_value(mod);
		if (found != null)
		{
			IvpLog.Info($"insert_active_int: name '{name}' already exists in name_hash!\n");
			return;
		}

		ints_name_hash.add_active_value(mod);
		mod.add_reference();

		mod.l_mod_manager = this;
	}

	public virtual void remove_active_float(IVP_U_Active_Float mod)
	{
		floats_name_hash.remove_active_value(mod);
	}

	public virtual void remove_active_int(IVP_U_Active_Int mod)
	{
		ints_name_hash.remove_active_value(mod);
	}

	public virtual void delay_active_float(IVP_U_Active_Float_Delayed mod)
	{
		if (delayed_active_floats.index_of(mod) == -1)
		{
			delayed_active_floats.add(mod);
		}
	}

	public virtual void delay_active_int(IVP_U_Active_Int_Delayed mod)
	{
		if (delayed_active_ints.index_of(mod) == -1)
		{
			delayed_active_ints.add(mod);
		}
	}

	public virtual void update_delayed_active_values()
	{
		{
			IVP_U_Active_Float_Delayed mod;
			int i;
			for (i = 0; i < delayed_active_floats.len(); i++)
			{
				mod = delayed_active_floats.element_at(i);
				mod.update_float();
			}
			delayed_active_floats.clear();
		}

		{
			IVP_U_Active_Int_Delayed mod;
			int i;
			for (i = 0; i < delayed_active_ints.len(); i++)
			{
				mod = delayed_active_ints.element_at(i);
				mod.update_int();
			}
			delayed_active_ints.clear();
		}
	}

	public virtual void refresh_psi_active_values(IVP_Environment env)
	{
		if (mod_current_time != null)
		{
			mod_current_time.set_double(env.get_current_time().get_time());
		}
		update_delayed_active_values();
	}

	public virtual IVP_U_Active_Float install_active_float(string i_name, IVP_DOUBLE value)
	{
		search_active_value.name = i_name;
		IVP_U_Active_Float mod = (IVP_U_Active_Float)floats_name_hash.find_active_value(search_active_value);
		search_active_value.name = null;

		if (mod != null) return mod;

		IVP_U_Active_Terminal_Double atd = new IVP_U_Active_Terminal_Double(i_name, value);
		this.insert_active_float(atd);
		return atd;
	}

	public virtual IVP_U_Active_Terminal_Double create_active_float(string i_name, IVP_DOUBLE value)
	{
		search_active_value.name = i_name;
		IVP_U_Active_Float mod = (IVP_U_Active_Float)floats_name_hash.find_active_value(search_active_value);
		search_active_value.name = null;

		if (mod != null) return null;

		IVP_U_Active_Terminal_Double atd = new IVP_U_Active_Terminal_Double(i_name, value);
		this.insert_active_float(atd);
		return atd;
	}

	public virtual IVP_U_Active_Terminal_Int create_active_int(string i_name, int value)
	{
		search_active_value.name = i_name;
		IVP_U_Active_Int mod = (IVP_U_Active_Int)ints_name_hash.find_active_value(search_active_value);
		search_active_value.name = null;
		if (mod != null) return null;

		IVP_U_Active_Terminal_Int atd = new IVP_U_Active_Terminal_Int(i_name, value);
		this.insert_active_int(atd);
		return atd;
	}

	public virtual IVP_U_Active_Int install_active_int(string i_name, int value)
	{
		search_active_value.name = i_name;
		IVP_U_Active_Int mod = (IVP_U_Active_Int)ints_name_hash.find_active_value(search_active_value);
		search_active_value.name = null;
		if (mod != null) return mod;

		IVP_U_Active_Terminal_Int atd = new IVP_U_Active_Terminal_Int(i_name, value);
		this.insert_active_int(atd);
		return atd;
	}
}

public partial class IVP_U_Active_Value
{
	public IVP_U_Active_Value(string name_)
	{
		name = p_strdup(name_);
		reference_count = 0;
	}
}

public abstract partial class IVP_U_Active_Float
{
	protected IVP_U_Active_Float(string i_name) : base(i_name)
	{
		this.last_update = 0;
		this.l_mod_manager = null;
		this.double_value = 0.0f;
	}

	public void update_derived()
	{

		for (int i = derived_mods.len() - 1; i >= 0; i--)
		{
			IVP_U_Active_Float_Listener mod = derived_mods.element_at(i);
			mod.active_float_changed(this);
		}
	}
}

public abstract partial class IVP_U_Active_Int
{
	protected IVP_U_Active_Int(string i_name) : base(i_name)
	{
		this.last_update = 0;
		this.l_mod_manager = null;
		this.int_value = 0;
	}

	public void update_derived()
	{

		for (int i = derived_mods.len() - 1; i >= 0; i--)
		{
			IVP_U_Active_Int_Listener mod = derived_mods.element_at(i);
			mod.active_int_changed(this);
		}
	}
}

public partial class IVP_U_Active_Terminal_Double
{
	public IVP_U_Active_Terminal_Double(string i_name, IVP_DOUBLE new_value) : base(i_name)
	{
		this.double_value = new_value;
		this.old_value = new_value;
	}

	public virtual void update_float()
	{
		if (this.double_value != old_value)
		{
			this.old_value = double_value;
			this.update_derived();
		}
	}

	public virtual void set_double(IVP_DOUBLE new_value, IVP_BOOL delayed_update = IVP_FALSE)
	{
		this.double_value = new_value;
		change_meter++;
		if (delayed_update != IVP_FALSE && l_mod_manager != null)
		{
			l_mod_manager.delay_active_float(this);
		}
		else
		{
			this.update_float();
		}
	}

	public override int print()
	{
		IvpLog.Info("DoubleVal");
		return 0;
	}
}

public partial class IVP_U_Active_Terminal_Int
{
	public IVP_U_Active_Terminal_Int(string i_name, int new_value) : base(i_name)
	{
		this.int_value = new_value;
		this.old_value = new_value;
	}

	public virtual void update_int()
	{
		if (this.int_value != old_value)
		{
			this.old_value = int_value;
			this.update_derived();
		}
	}

	public virtual void set_int(int new_value, IVP_BOOL delayed_update = IVP_FALSE)
	{
		this.int_value = new_value;
		IVP_U_Active_Float.change_meter++;

		if (delayed_update != IVP_FALSE && l_mod_manager != null)
		{
			l_mod_manager.delay_active_int(this);
		}
		else
		{
			this.update_int();
		}
	}

	public override int print()
	{
		IvpLog.Info("IntVal");
		return 0;
	}
}
