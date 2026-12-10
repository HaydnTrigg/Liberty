namespace Liberty.Physics;

public partial class IVP_Cache_Object
{
	internal IVP_Time_CODE valid_until_time_code;
	internal int reference_count;
	internal IVP_Real_Object @object;

	public void remove_reference()
	{
		reference_count--;
	}

	public IVP_U_Quat q_world_f_object;
	public IVP_U_Matrix m_world_f_object;
	public IVP_U_Point core_pos;
}

public partial class IVP_Cache_Object_Manager
{
	internal int n_cache_objects;
	internal int reuse_loop_index;
	internal IVP_Cache_Object[] cache_objects_buffer;

	public IVP_Cache_Object cache_object_at(int i)
	{
		return cache_objects_buffer[i];
	}
}

public partial class IVP_Real_Object
{
	public IVP_Cache_Object get_cache_object()
	{
		if (this.cache_object == null)
		{
			IVP_Environment env = get_environment();
			this.cache_object = env.get_cache_object_manager().get_cache_object(this);
		}
		this.cache_object.reference_count++;
		if (IVP_MTIS_SIMULATED(this.flags.object_movement_state))
		{
			IVP_Environment env = get_environment();
			if (env.get_current_time_code() > cache_object.valid_until_time_code)
			{
				cache_object.update_cache_object();
			}
		}
		return cache_object;
	}

	public IVP_Cache_Object get_cache_object_no_lock()
	{
		if (this.cache_object == null)
		{
			IVP_Environment env = get_environment();
			this.cache_object = env.get_cache_object_manager().get_cache_object(this);
		}
		if (IVP_MTIS_SIMULATED(this.flags.object_movement_state))
		{
			IVP_Environment env = get_environment();
			if (env.get_current_time_code() > cache_object.valid_until_time_code)
			{
				cache_object.update_cache_object();
			}
		}
		return cache_object;
	}
}
