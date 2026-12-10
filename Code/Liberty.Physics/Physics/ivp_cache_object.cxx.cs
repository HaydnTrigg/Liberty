namespace Liberty.Physics;

public partial class IVP_Cache_Object_Manager
{
	public static void invalid_cache_object(IVP_Real_Object @object)
	{
		if (@object.cache_object != null)
		{
			@object.cache_object.@object = null;
			@object.cache_object = null;
		}
	}

	public IVP_Cache_Object get_cache_object(IVP_Real_Object @object)
	{
		IVP_Cache_Object co;
		while ((co = cache_object_at(reuse_loop_index)).reference_count != 0)
		{
			reuse_loop_index = (reuse_loop_index + 1) & (n_cache_objects - 1);
		}
		reuse_loop_index = (reuse_loop_index + 1) & (n_cache_objects - 1);
		IVP_Real_Object obj = co.@object;
		if (obj != null)
		{
			invalid_cache_object(obj);
		}
		co.@object = @object;
		@object.cache_object = co;

		co.valid_until_time_code = 0;
		if (!IVP_MTIS_SIMULATED(@object.flags.object_movement_state))
		{
			co.update_cache_object();
		}

		return co;
	}

	public IVP_Cache_Object_Manager(int number_of_cache_elements)
	{
		this.n_cache_objects = number_of_cache_elements;
		this.cache_objects_buffer = new IVP_Cache_Object[number_of_cache_elements];
		for (int i = 0; i < number_of_cache_elements; i++)
		{
			this.cache_objects_buffer[i] = new IVP_Cache_Object();
		}
		this.reuse_loop_index = 0;
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		int i;
		for (i = 0; i < this.n_cache_objects; i++)
		{
			IVP_Cache_Object co = cache_object_at(i);
			if (co.@object != null)
			{
				invalid_cache_object(co.@object);
			}
		}
		this.cache_objects_buffer = null;
	}
}

public partial class IVP_Cache_Object
{
	public void update_cache_object()
	{
		IVP_Environment env = @object.get_environment();

		IVP_Time current_time = env.get_current_time();
		valid_until_time_code = env.get_current_time_code();

		IVP_Core core = @object.get_core();
		if (current_time - core.time_of_last_psi == 0.0f)
		{
			q_world_f_object = core.q_world_f_core_last_psi;
			m_world_f_object.vv.set(in core.pos_world_f_core_last_psi);
			core_pos.set(in core.pos_world_f_core_last_psi);
		}
		else
		{
			@object.get_core().inline_calc_at_quaternion(current_time, ref q_world_f_object);
			@object.get_core().inline_calc_at_position(current_time, ref m_world_f_object.vv);
			core_pos.set(in m_world_f_object.vv);
		}
		q_world_f_object.set_matrix(ref m_world_f_object);

		if (@object.flags.shift_core_f_object_is_zero == IVP_FALSE)
		{
			m_world_f_object.vmult4(in @object.shift_core_f_object, ref m_world_f_object.vv);
		}

		unsafe
		{
			if (@object.q_core_f_object != null)
			{
				q_world_f_object.inline_set_mult_quat(in q_world_f_object, in *@object.q_core_f_object);
				q_world_f_object.set_matrix(ref m_world_f_object);
			}
		}
	}

	public void transform_position_to_object_coords(in IVP_U_Point P_world, ref IVP_U_Point P_object_out)
	{
		this.m_world_f_object.inline_vimult4(in P_world, ref P_object_out);
	}

	public void transform_position_to_world_coords(in IVP_U_Float_Point P_object, ref IVP_U_Point P_world_out)
	{
		this.m_world_f_object.inline_vmult4(in P_object, ref P_world_out);
	}

	public void transform_vector_to_object_coords(in IVP_U_Float_Point P_world, ref IVP_U_Float_Point P_object_out)
	{
		this.m_world_f_object.inline_vimult3(in P_world, ref P_object_out);
	}

	public void transform_vector_to_world_coords(in IVP_U_Float_Point P_object, ref IVP_U_Float_Point P_world_out)
	{
		this.m_world_f_object.inline_vmult3(in P_object, ref P_world_out);
	}
}
