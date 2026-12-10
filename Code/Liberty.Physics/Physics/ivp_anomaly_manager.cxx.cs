
using System;

namespace Liberty.Physics;

public partial class IVP_Anomaly_Limits
{
	public IVP_Anomaly_Limits(IVP_BOOL delete_this_if_env_is_deleted_in = IVP_TRUE)
	{
		delete_this_if_env_is_deleted = delete_this_if_env_is_deleted_in;
		max_velocity = 2000.0f;
		max_angular_velocity_per_psi = (IVP_FLOAT)(IVP_PI * 0.5f);
		max_collisions_per_psi = 70000;
	}

	public virtual void environment_will_be_deleted(IVP_Environment env)
	{
		if (delete_this_if_env_is_deleted != IVP_FALSE)
		{
		}
	}
}

public unsafe partial class IVP_Anomaly_Manager
{
	public IVP_Anomaly_Manager(IVP_BOOL delete_this_if_env_is_deleted_in = IVP_TRUE)
	{
		delete_this_if_env_is_deleted = delete_this_if_env_is_deleted_in;
	}

	public virtual void environment_will_be_deleted(IVP_Environment env)
	{
		if (delete_this_if_env_is_deleted != IVP_FALSE)
		{
		}
	}

	public virtual void max_velocity_exceeded(IVP_Anomaly_Limits al, IVP_Core core, ref IVP_U_Float_Point velocity_in_out)
	{
		IVP_DOUBLE square_speed = velocity_in_out.quad_length();
		IVP_DOUBLE max_speed = al.get_max_velocity();
		velocity_in_out.mult(0.99f * max_speed / IVP_Inline_Math.ivp_sqrtf(square_speed));
	}

	public virtual void max_angular_velocity_exceeded(IVP_Anomaly_Limits al, IVP_Core core, ref IVP_U_Float_Point angular_velocity_in_out)
	{
		IVP_DOUBLE square_rot_speed = angular_velocity_in_out.quad_length();
		IVP_DOUBLE max_rot_speed = al.get_max_angular_velocity_per_psi() * core.environment.get_inv_delta_PSI_time();
		angular_velocity_in_out.mult(0.9f * max_rot_speed / IVP_Inline_Math.ivp_sqrtf(square_rot_speed));
	}

	public void solve_inter_penetration_simple(IVP_Real_Object obj0, IVP_Real_Object obj1)
	{
		IVP_Environment env = obj0.get_environment();
		IVP_DOUBLE d_time = env.get_delta_PSI_time();
		IVP_Core core0 = obj0.get_core();
		IVP_Core core1 = obj1.get_core();

		ref readonly IVP_U_Matrix m_world_f_core0 = ref core0.get_m_world_f_core_PSI();
		ref readonly IVP_U_Matrix m_world_f_core1 = ref core1.get_m_world_f_core_PSI();

		IVP_U_Float_Point vec01 = default;
		vec01.subtract(in m_world_f_core1.vv, in m_world_f_core0.vv);
		if (vec01.real_length_plus_normize() < 0.01f)
		{
			vec01.set(1.0f, 0.0f, 0.0f);
		}

		IVP_DOUBLE speed_change = get_push_speed_penetration(obj0, obj1);

		if (IVP_MTIS_SIMULATED(core0.movement_state))
		{
			IVP_U_Float_Point p0 = default;
			p0.set_multiple(in vec01, -speed_change * core0.get_mass());
			obj0.async_push_object_ws(in m_world_f_core0.vv, in p0);
			IVP_U_Float_Point rot_speed_object = new IVP_U_Float_Point(d_time, 0, 0);
			obj0.async_add_rot_speed_object_cs(in rot_speed_object);
		}

		if (IVP_MTIS_SIMULATED(core1.movement_state))
		{
			IVP_U_Float_Point p1 = default;
			p1.set_multiple(in vec01, speed_change * core1.get_mass());
			obj1.async_push_object_ws(in m_world_f_core0.vv, in p1);
			IVP_U_Float_Point rot_speed_object = new IVP_U_Float_Point(d_time, 0, 0);
			obj1.async_add_rot_speed_object_cs(in rot_speed_object);
		}
	}

	public virtual void inter_penetration(IVP_Mindist mindist, IVP_Real_Object obj0, IVP_Real_Object obj1)
	{
		Span<IVP_Real_Object> my_objects = new IVP_Real_Object[2];
		my_objects[0] = obj0;
		my_objects[1] = obj1;
		int swapped = 0;

		if (obj1.get_core().physical_unmoveable != IVP_FALSE)
		{
			swapped = 1;
		}

		if (my_objects[swapped].get_core().physical_unmoveable == IVP_FALSE)
		{
			solve_inter_penetration_simple(obj0, obj1);
			return;
		}

		if (mindist.synapse[swapped].get_status() > IVP_ST_TRIANGLE)
		{
			solve_inter_penetration_simple(obj0, obj1);
			return;
		}

		IVP_Real_Object moving_obj = my_objects[1 - swapped];
		IVP_U_Point world_pos_moving = default;
		ref readonly IVP_U_Matrix world_mat = ref moving_obj.get_core().get_m_world_f_core_PSI();
		world_pos_moving.set(in world_mat.vv);

		IVP_Cache_Object unmovable_cache = my_objects[swapped].get_cache_object_no_lock();
		IVP_U_Point obj_pos_moving = default;
		unmovable_cache.m_world_f_object.vimult4(in world_pos_moving, ref obj_pos_moving);

		IVP_Compact_Ledge* my_compact_ledge = mindist.synapse[swapped].get_ledge();
		IVP_Compact_Triangle* my_compact_triangle = my_compact_ledge->get_first_triangle();

		IVP_U_Point push_direction = default;
		push_direction.set(1.0f, 0.0f, 0.0f);
		IVP_DOUBLE biggest_dist = -P_DOUBLE_MAX;

		for (int i = 0; i < my_compact_ledge->get_n_triangles(); i++)
		{
			IVP_Array3<IVP_U_Point> three_points = default;
			three_points[0].set(in *my_compact_triangle->get_edge(0)->get_start_point(my_compact_ledge));
			three_points[1].set(in *my_compact_triangle->get_edge(1)->get_start_point(my_compact_ledge));
			three_points[2].set(in *my_compact_triangle->get_edge(2)->get_start_point(my_compact_ledge));

			IVP_U_Hesse hesse_plane = default;
			hesse_plane.calc_hesse(in three_points[0], in three_points[2], in three_points[1]);
			hesse_plane.normize_hesse();

			IVP_DOUBLE distance = hesse_plane.get_dist(in obj_pos_moving);
			if (distance > biggest_dist)
			{
				biggest_dist = distance;
				push_direction.set(in hesse_plane);
			}

			my_compact_triangle = my_compact_triangle->get_next_tri();
		}

		IVP_U_Point world_push_dir = default;
		unmovable_cache.m_world_f_object.vmult3(in push_direction, ref world_push_dir);

		IVP_U_Float_Point world_push_vec = default;
		world_push_vec.set(in world_push_dir);

		IVP_DOUBLE speed_change = get_push_speed_penetration(obj0, obj1);

		IVP_Core moving_core = moving_obj.get_core();
		if (IVP_MTIS_SIMULATED(moving_core.movement_state))
		{
			world_push_vec.mult(speed_change);
			moving_obj.async_add_speed_object_ws(in world_push_vec);
		}
	}

	public virtual IVP_FLOAT get_push_speed_penetration(IVP_Real_Object obj0, IVP_Real_Object obj1)
	{
		IVP_DOUBLE d_time = obj0.get_environment().get_delta_PSI_time();
		IVP_DOUBLE grav = obj0.get_environment().get_gravity().real_length();
		IVP_DOUBLE speed_change = (grav * 2.0f) * d_time;
		return speed_change;
	}

	public virtual IVP_BOOL max_collisions_exceeded_check_freezing(IVP_Anomaly_Limits al, IVP_Core core)
	{
		return IVP_TRUE;
	}
}
