using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public partial class IVP_Template_Controller_Motion
{
	public IVP_Template_Controller_Motion()
	{
		force_factor = 0;
		damp_factor = 0;
		torque_factor = 0;
		angular_damp_factor = 0;
		max_translation_force = default;
		max_torque = 0;

		max_translation_force.set(1e6f, 1e6f, 1e6f);
		max_torque = 1e6f;
		force_factor = 0.8f;
		damp_factor = 1.0f;

		torque_factor = 0.8f;
		angular_damp_factor = 1.0f;
	}
}

public partial class IVP_Controller_Motion
{
	public IVP_Controller_Motion(IVP_Real_Object obj, IVP_Template_Controller_Motion templ)
	{
		this.target_pos_ws.set_to_zero();
		this.target_q_world_f_core.init();

		max_translation_force.set(in templ.max_translation_force);
		max_torque.set(templ.max_torque, templ.max_torque, templ.max_torque);
		force_factor = templ.force_factor;
		damp_factor = templ.damp_factor;

		torque_factor = templ.torque_factor;
		angular_damp_factor = templ.angular_damp_factor;

		this.l_environment = obj.get_environment();
		this.core = obj.get_core();
		this.real_object = obj;
		IVP_Controller_Manager.add_controller_to_core(this, core);
	}

	public virtual void do_simulation_controller(IVP_Event_Sim es, IVP_U_Vector<IVP_Core> core_list)
	{

		ref readonly IVP_U_Matrix m_world_f_core = ref core.get_m_world_f_core_PSI();
		ref readonly IVP_U_Point cur_pos_ws = ref m_world_f_core.get_position();

		IVP_U_Float_Point delta_position = default; delta_position.inline_subtract_and_mult(in this.target_pos_ws, in cur_pos_ws, this.force_factor);
		delta_position.add_multiple(in core.speed, -es.delta_time * this.damp_factor);

		IVP_DOUBLE inv_d_time = es.i_delta_time;
		{

			IVP_DOUBLE qidt = es.i_delta_time * es.i_delta_time;
			for (int i = 2; i >= 0; i--)
			{
				IVP_FLOAT axis_force = delta_position.k[i] * core.get_mass() * qidt;
				if (IVP_Inline_Math.fabsd(axis_force) < max_translation_force.k[i]) continue;

				if (delta_position.k[i] < 0)
				{
					delta_position.k[i] = -max_translation_force.k[i] * core.get_inv_mass() * es.delta_time * es.delta_time;
				}
				else
				{
					delta_position.k[i] = max_translation_force.k[i] * core.get_inv_mass() * es.delta_time * es.delta_time;
				}
			}
			core.speed.add_multiple(in delta_position, inv_d_time);
		}

		{

			IVP_U_Quat target_q_core_f_world = default; target_q_core_f_world.set_invert_unit_quat(in target_q_world_f_core);
			IVP_U_Quat delta_quat_core_f_core = default; delta_quat_core_f_core.set_mult_quat(in target_q_core_f_world, in core.q_world_f_core_next_psi);

			IVP_U_Float_Point delta_angles_now_cs = default;
			delta_quat_core_f_core.get_angles(ref delta_angles_now_cs);

			if (target_q_world_f_core.acos_quat(in core.q_world_f_core_next_psi) < 0)
			{
				delta_angles_now_cs.mult(this.torque_factor * inv_d_time);
			}
			else
			{
				delta_angles_now_cs.mult(-this.torque_factor * inv_d_time);
			}


			IVP_U_Float_Point rot_speed_change_cs = default;
			rot_speed_change_cs.add_multiple(in delta_angles_now_cs, in core.rot_speed, -this.angular_damp_factor);

			for (int i = 2; i >= 0; --i)
			{
				IVP_FLOAT rot_force = rot_speed_change_cs.k[i] * inv_d_time * core.get_rot_inertia().k[i];
				if (IVP_Inline_Math.fabsd(rot_force) < max_torque.k[i]) continue;

				if (rot_force < 0)
				{
					rot_speed_change_cs.k[i] = -max_torque.k[i] * core.get_inv_rot_inertia().k[i] * es.delta_time;
				}
				else
				{
					rot_speed_change_cs.k[i] = max_torque.k[i] * core.get_inv_rot_inertia().k[i] * es.delta_time;
				}
			}
			core.rot_speed.add(in rot_speed_change_cs);
		}
	}

	public virtual void core_is_going_to_be_deleted_event(IVP_Core core_i)
	{
		Delete();
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		IVP_Controller_Manager.remove_controller_from_core(this, core);
	}
}

public partial class IVP_Template_Controller_Golem
{
	public IVP_Template_Controller_Golem()
	{
		max_delta_position = 10.0f;
		max_delta_orientation = (IVP_FLOAT)(0.5f * IVP_PI);
		max_integrated_delta_position = 10.0f;
		max_golem_force = P_FLOAT_MAX;
		filter_dtime = 5.0f;
	}
}

public abstract partial class IVP_Controller_Golem
{
	public IVP_Controller_Golem(IVP_Real_Object o, IVP_Template_Controller_Golem t) : base(o, t)
	{
		integrated_delta_position = 0.0f;


		max_delta_position = t.max_delta_position;
		max_delta_orientation = t.max_delta_orientation;
		max_integrated_delta_position = t.max_integrated_delta_position;
		max_golem_force = t.max_golem_force;
		filter_dtime = t.filter_dtime;

		angular_velocity_set = IVP_FALSE;
		i_delta_prime_orientation_time = 1.0f;
		prime_position_ws.set_to_zero();
		velocity_ws.set_to_zero();
		prime_orientation_0.init();
		prime_orientation_1.init();

	}

	protected void beam_object_to_target_position(IVP_Event_Sim es)
	{
		real_object.beam_object_to_new_position(in target_q_world_f_core, in target_pos_ws, IVP_TRUE);
	}

	public override void do_simulation_controller(IVP_Event_Sim es, IVP_U_Vector<IVP_Core> cores)
	{

		IVP_Time current_time = es.environment.get_current_time();

		{
			IVP_FLOAT dt = current_time - time_of_prime_position;
			target_pos_ws.add_multiple(in prime_position_ws, in velocity_ws, dt);
		}

		if (angular_velocity_set == IVP_FALSE)
		{
			target_q_world_f_core = prime_orientation_0;
		}
		else
		{
			IVP_FLOAT dt = current_time - time_of_prime_orientation_0;
			target_q_world_f_core.set_interpolate_smoothly(in prime_orientation_0, in prime_orientation_1, dt * i_delta_prime_orientation_time);
		}

		ref readonly IVP_U_Matrix m_world_f_core = ref core.get_m_world_f_core_PSI();
		ref readonly IVP_U_Point cur_pos_ws = ref m_world_f_core.get_position();

		IVP_U_Float_Point delta_position = default; delta_position.subtract(in this.target_pos_ws, in cur_pos_ws);


		if (real_object.flags.shift_core_f_object_is_zero == IVP_FALSE)
		{
			IVP_U_Float_Point shift_cs_os_ws = default;
			m_world_f_core.vmult3(in real_object.get_shift_core_f_object(), ref shift_cs_os_ws);
			delta_position.subtract(in shift_cs_os_ws);
		}


		IVP_DOUBLE qdist = delta_position.quad_length();
		integrated_delta_position = integrated_delta_position * 0.9f + qdist;

		if (qdist > max_delta_position * max_delta_position)
		{
			resolve_for_problem(es, IVP_GP_FAR_DISTANCE);
			return;
		}

		delta_position.mult(this.force_factor);
		delta_position.add_multiple(in velocity_ws, es.delta_time * this.damp_factor);
		delta_position.add_multiple(in core.speed, -es.delta_time * this.damp_factor);

		IVP_DOUBLE inv_d_time = es.i_delta_time;
		{
			IVP_DOUBLE qidt = es.i_delta_time * es.i_delta_time;
			for (int i = 2; i >= 0; i--)
			{
				IVP_FLOAT axis_force = delta_position.k[i] * core.get_mass() * qidt;
				if (IVP_Inline_Math.fabsd(axis_force) < max_translation_force.k[i]) continue;

				if (delta_position.k[i] < 0)
				{
					delta_position.k[i] = -max_translation_force.k[i] * core.get_inv_mass() * es.delta_time * es.delta_time;
				}
				else
				{
					delta_position.k[i] = max_translation_force.k[i] * core.get_inv_mass() * es.delta_time * es.delta_time;
				}
			}
			core.speed.add_multiple(in delta_position, inv_d_time);
		}

		{

			IVP_U_Quat target_q_core_f_world = default; target_q_core_f_world.set_invert_unit_quat(in target_q_world_f_core);
			IVP_U_Quat delta_quat_core_f_core = default; delta_quat_core_f_core.set_mult_quat(in target_q_core_f_world, in core.q_world_f_core_next_psi);

			IVP_U_Float_Point delta_angles_now_cs = default;
			delta_quat_core_f_core.get_angles(ref delta_angles_now_cs);

			if (delta_angles_now_cs.quad_length() > max_delta_orientation * max_delta_orientation)
			{
				resolve_for_problem(es, IVP_GP_BIG_ANGLE);
				return;
			}

			if (target_q_world_f_core.acos_quat(in core.q_world_f_core_next_psi) < 0)
			{
				delta_angles_now_cs.mult(this.torque_factor * inv_d_time);
			}
			else
			{
				delta_angles_now_cs.mult(-this.torque_factor * inv_d_time);
			}


			IVP_U_Float_Point rot_speed_change_cs = default;
			rot_speed_change_cs.add_multiple(in delta_angles_now_cs, in core.rot_speed, -this.damp_factor);

			for (int i = 2; i >= 0; --i)
			{
				IVP_FLOAT rot_force = rot_speed_change_cs.k[i] * inv_d_time * core.get_rot_inertia().k[i];
				if (IVP_Inline_Math.fabsd(rot_force) < max_torque.k[i]) continue;

				if (rot_force < 0)
				{
					rot_speed_change_cs.k[i] = -max_torque.k[i] * core.get_inv_rot_inertia().k[i] * es.delta_time;
				}
				else
				{
					rot_speed_change_cs.k[i] = max_torque.k[i] * core.get_inv_rot_inertia().k[i] * es.delta_time;
				}
			}
			core.rot_speed.add(in rot_speed_change_cs);
		}
	}


	public void set_prime_position(in IVP_U_Point position, in IVP_U_Float_Point velocity, in IVP_Time time)
	{
		time_of_prime_position = time;
		prime_position_ws.set(in position);
		velocity_ws.set(in velocity);
		l_environment.get_controller_manager().ensure_core_in_simulation(core);
	}

	public override void reset_time(IVP_Time offset)
	{
		time_of_prime_position -= offset;
	}

	public void set_prime_orientation(in IVP_U_Quat orientation0, in IVP_Time time0, in IVP_U_Quat orientation1, IVP_FLOAT dt)
	{
		prime_orientation_0 = orientation0;

		if (!Unsafe.IsNullRef(in orientation1))
		{
			prime_orientation_1 = orientation1;
			angular_velocity_set = IVP_TRUE;
			i_delta_prime_orientation_time = 1.0f / dt;
		}
		else
		{
			angular_velocity_set = IVP_FALSE;
		}
		time_of_prime_orientation_0 = time0;
		l_environment.get_controller_manager().ensure_core_in_simulation(core);
	}

	public void set_prime_orientation(in IVP_U_Quat orientation0, in IVP_Time time0) { set_prime_orientation(in orientation0, in time0, in Unsafe.NullRef<IVP_U_Quat>(), 0.0f); }
}
