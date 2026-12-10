
using System;
using System.Runtime.CompilerServices;
using static Liberty.Physics.ivp_impact_cxx;

namespace Liberty.Physics;

internal static class ivp_impact_cxx
{
	public const float IVP_SAFETY_FACTOR_FOR_DELAY = 1.2f;
	public const float IVP_ROT_MAX_UNCERTAINTY = 0.5f;
	public const float IVP_COLL_DETECT_MIN_INV_TIME = 200.0f;
	public const float IVP_SPEED_ADDON_SYSTEM_IMPACT = 0.01f;
	public const float IVP_INV_HALF_CONSERVATION_STEPS = 0.5f;
	public const int MAXIMUM_SYSTEM_PUSH_NUMBER = 5000;
	public const float MINIMAL_IMPACT_VELOCITY_FIXPOINT = -11.552f;
	public const float IMPACT_EPS = 10E-5f;
}

public class IVP_Vector_of_Hull_Managers_256 : IVP_U_Vector<IVP_Hull_Manager_Base>
{
	public IVP_Vector_of_Hull_Managers_256() : base(256, true) { }
}

public partial class IVP_Mindist
{
	public IVP_Contact_Point try_to_generate_managed_friction(ref IVP_Friction_System associated_fs, ref IVP_BOOL having_new, IVP_Simulation_Unit sim_unit_not_destroy, IVP_BOOL call_recalc_svals)
	{
		IVP_Mindist my_dist = this;
		IVP_Real_Object obj0 = get_sorted_synapse(0).l_obj;
		IVP_Real_Object obj1 = get_sorted_synapse(1).l_obj;

		IVP_Friction_System fr_sys0, fr_sys1;
		IVP_Friction_Info_For_Core fr_info0, fr_info1;

		IVP_Core core0 = obj0.friction_core;
		IVP_Core core1 = obj1.friction_core;

		if (core0.physical_unmoveable != IVP_FALSE)
		{
			IVP_Core temp_core;
			temp_core = core0;
			core0 = core1;
			core1 = temp_core;
		}

		fr_info0 = core0.moveable_core_has_friction_info();

		IVP_Environment my_env = core0.environment;
		IVP_Contact_Point friction_dist;
		IVP_BOOL gen_success = IVP_FALSE;

		friction_dist = IVP_Friction_Manager.generate_contact_point(my_dist, ref gen_success);
		if (friction_dist == null)
		{
			having_new = IVP_FALSE;
			return null;
		}
		{
			if (gen_success != IVP_TRUE)
			{
				associated_fs = fr_info0.l_friction_system;
				having_new = IVP_FALSE;
				if (call_recalc_svals != IVP_FALSE)
				{
					friction_dist.recalc_friction_s_vals();
					friction_dist.read_materials_for_contact_situation(friction_dist.tmp_contact_info);
				}
				return friction_dist;
			}
		}
		if (call_recalc_svals != IVP_FALSE)
		{
			friction_dist.recalc_friction_s_vals();
			friction_dist.read_materials_for_contact_situation(friction_dist.tmp_contact_info);
		}

		{
			IVP_Event_Friction event_friction = new IVP_Event_Friction();
			IVP_Environment env = obj0.get_environment();
			event_friction.environment = env;
			event_friction.contact_situation = friction_dist.tmp_contact_info;
			event_friction.friction_handle = friction_dist;
			env.fire_event_friction_created(event_friction);
			{
				if (obj0.flags.collision_listener_exists != 0)
				{
					IVP_Cluster_Manager clus_man = env.get_cluster_manager();
					clus_man.fire_event_friction_created(obj0, event_friction);
				}
				if (obj1.flags.collision_listener_exists != 0)
				{
					IVP_Cluster_Manager clus_man = env.get_cluster_manager();
					clus_man.fire_event_friction_created(obj1, event_friction);
				}
			}
		}

		having_new = IVP_TRUE;

		IVP_Friction_System affected_fs;

		if (fr_info0 != null)
		{
			fr_sys0 = fr_info0.l_friction_system;
			fr_info1 = core1.get_friction_info(fr_sys0);
			if (fr_info1 != null)
			{
				fr_sys0.add_dist_to_system(friction_dist);
				fr_sys0.dist_added_update_pair_info(friction_dist);
				affected_fs = fr_sys0;
			}
			else
			{
				if (core1.physical_unmoveable != IVP_FALSE)
				{
					goto add_second_to_first;
				}
				fr_info1 = core1.moveable_core_has_friction_info();
				if (fr_info1 != null)
				{
					fr_sys0.fusion_friction_systems(fr_info1.l_friction_system);
					goto add_second_to_first_dist_only;
				}
			add_second_to_first:
				fr_info1 = new IVP_Friction_Info_For_Core();
				fr_info1.l_friction_system = fr_sys0;
				core1.add_friction_info(fr_info1);
				fr_sys0.add_core_to_system(core1);

			add_second_to_first_dist_only:
				fr_sys0.add_dist_to_system(friction_dist);
				fr_sys0.dist_added_update_pair_info(friction_dist);
				affected_fs = fr_sys0;
			}
		}
		else
		{
			fr_info0 = new IVP_Friction_Info_For_Core();

			if (core1.physical_unmoveable != IVP_FALSE)
			{
				goto new_system_for_both_objects;
			}
			fr_info1 = core1.moveable_core_has_friction_info();
			if (fr_info1 != null)
			{
				fr_sys1 = fr_info1.l_friction_system;
				fr_info0.l_friction_system = fr_sys1;
				core0.add_friction_info(fr_info0);
				fr_sys1.add_core_to_system(core0);
				fr_sys1.add_dist_to_system(friction_dist);
				fr_sys1.dist_added_update_pair_info(friction_dist);
				affected_fs = fr_sys1;
				goto system_chosen;
			}
		new_system_for_both_objects:
			IVP_Friction_System new_system;
			new_system = new IVP_Friction_System(my_env);
			fr_info1 = new IVP_Friction_Info_For_Core();
			fr_info0.l_friction_system = new_system;
			fr_info1.l_friction_system = new_system;
			core1.add_friction_info(fr_info1);
			core0.add_friction_info(fr_info0);

			new_system.add_dist_to_system(friction_dist);
			new_system.dist_added_update_pair_info(friction_dist);
			new_system.add_core_to_system(core0);
			new_system.add_core_to_system(core1);
			affected_fs = new_system;
		}

	system_chosen:
		fr_info0.friction_info_insert_friction_dist(friction_dist);
		fr_info1.friction_info_insert_friction_dist(friction_dist);

		associated_fs = affected_fs;
		friction_dist.calc_virtual_mass_of_mindist();

		IVP_Simulation_Unit sim0, sim1;
		sim0 = core0.sim_unit_of_core;
		sim1 = core1.sim_unit_of_core;

		if ((core1.physical_unmoveable | core0.physical_unmoveable) == IVP_FALSE)
		{
			if (sim0 != sim1)
			{
				if (sim1 == sim_unit_not_destroy)
				{
					sim1.fusion_simulation_unities(sim0);
					sim0.Delete();
				}
				else
				{
					sim0.fusion_simulation_unities(sim1);
					sim1.Delete();
				}
			}
		}
		return friction_dist;
	}

	public virtual void do_impact()
	{
		IVP_Environment env;
		env = get_environment();

		IVP_Real_Object[] objects = new IVP_Real_Object[2];

		for (int i = 0; i < 2; i++)
		{
			IVP_Synapse_Real syn = this.get_synapse(i);
			IVP_Real_Object obj = syn.l_obj;
			objects[i] = obj;
			obj.revive_object_for_simulation();
		}

		env.sim_unit_mem.start_memory_transaction();

		for (int j = 0; j < 2; j++)
		{
			IVP_Core core = objects[j].get_core();
			if (IVP_MTIS_SIMULATED(core.movement_state) && core.pinned == IVP_FALSE)
			{
				core.synchronize_with_rot_z();
			}
		}

		env.mindist_event_timestamp_reference++;

		IVP_Impact_Solver_Long_Term.do_impact_of_two_objects(this, objects[0], objects[1]);
		env.sim_unit_mem.end_memory_transaction();
	}
}

public ref partial struct IVP_Impact_Solver
{
	private void get_relative_speed_vector()
	{
		IVP_U_Float_Point world_speed0 = default, world_speed1 = default;
		core[0].get_surface_speed_on_test(in obj_point_0, in trans_speed[0], in rot_speed[0], ref world_speed0);
		core[1].get_surface_speed_on_test(in obj_point_1, in trans_speed[1], in rot_speed[1], ref world_speed1);
		relative_world_speed.subtract(in world_speed1, in world_speed0);
	}

	private void get_world_push_direction()
	{

		IVP_U_Float_Point part_in_direction_surf = default;

		world_push_direction.set(in relative_world_speed);
		world_push_direction.fast_normize();

		IVP_DOUBLE angle = world_push_direction.dot_product(in surf_normal);

		if ((angle > 0.0f))
		{
			world_push_direction.set(in integral_pushes_world);
			world_push_direction.fast_normize();
			return;
		}

		if (two_friction_values == IVP_FALSE)
		{
			if ((angle > -cos_friction))
			{
				IVP_DOUBLE mangle = -angle;
				part_in_direction_surf.add_multiple(in world_push_direction, in surf_normal, mangle);
				part_in_direction_surf.normize();
				part_in_direction_surf.mult(sin_friction);

				world_push_direction.add_multiple(in part_in_direction_surf, in surf_normal, -cos_friction);

			}
		}
		else
		{
			get_world_push_direction_two_friction(angle);
		}
	}

	private void get_world_push_direction_two_friction(IVP_FLOAT part_direction_surf_normal)
	{
		IVP_U_Float_Point part_in_direction_surf = default;
		IVP_DOUBLE mangle = -part_direction_surf_normal;
		part_in_direction_surf.add_multiple(in world_push_direction, in surf_normal, mangle);
		IVP_FLOAT length_direction_surf = part_in_direction_surf.real_length_plus_normize();

		IVP_DOUBLE part_second_friction = part_in_direction_surf.dot_product(in world_direction_second_friction);

		IVP_FLOAT abs_second_part = IVP_Inline_Math.fabsd(part_second_friction);
		IVP_FLOAT angle_2d = IVP_Inline_Math.asind(abs_second_part);
		IVP_FLOAT axis_first_friction = IVP_Inline_Math.approx5_cos(angle_2d);
		IVP_FLOAT axis_second_friction = abs_second_part;
		IVP_FLOAT quad_len_allowed = axis_first_friction * axis_first_friction * sin_friction * sin_friction + axis_second_friction * axis_second_friction * sin_second_friction * sin_second_friction;

		if (length_direction_surf * length_direction_surf > quad_len_allowed)
		{
			IVP_FLOAT allowed_len = IVP_Inline_Math.ivp_sqrtf(quad_len_allowed);

			IVP_FLOAT length_angle = IVP_Inline_Math.asind(allowed_len);
			IVP_FLOAT cos_part = IVP_Inline_Math.approx5_cos(length_angle);
			IVP_U_Float_Point world_push_dir_fl = default;
			world_push_dir_fl.set_multiple(in surf_normal, -cos_part);
			world_push_direction.set(in world_push_dir_fl);
			world_push_direction.add_multiple(in part_in_direction_surf, allowed_len);
		}

	}

	private void confirm_impact(int core_nr)
	{
		IVP_Core c = core[core_nr];
		c.speed.set(in trans_speed[core_nr]);
		c.rot_speed.set(in rot_speed[core_nr]);
		IVP_Anomaly_Limits al = c.environment.get_anomaly_limits();

		if (c.impacts_since_last_PSI > al.get_max_collisions_per_psi())
		{
			IVP_Anomaly_Manager am = c.environment.get_anomaly_manager();
			c.temporarily_unmovable = am.max_collisions_exceeded_check_freezing(al, c);
		}
	}

	private void undo_push()
	{
		if (core[0].physical_unmoveable == IVP_FALSE)
		{
			rot_speed[0].subtract(in rot_speed_change[0]);
			trans_speed[0].subtract(in trans_speed_change[0]);
		}
		if (core[1].physical_unmoveable == IVP_FALSE)
		{
			rot_speed[1].subtract(in rot_speed_change[1]);
			trans_speed[1].subtract(in trans_speed_change[1]);
		}
	}

	private void do_rescue_push(scoped ref IVP_U_Float_Point push_dir_norm, IVP_BOOL panic_mode)
	{
		IVP_U_Point world_point_obj0 = default, world_point_obj1 = default;
		m_world_f_core(0).vmult4(in obj_point(0), ref world_point_obj0);
		m_world_f_core(1).vmult4(in obj_point(1), ref world_point_obj1);

		IVP_U_Float_Point diff_vec_world = default;

		diff_vec_world.set_multiple(in push_dir_norm, -1.0f);

		IVP_U_Float_Point translation = default, rotation = default, world_speed0 = default, world_speed1 = default;

		rotation.set(in rot_speed[0]);
		translation.set(in trans_speed[0]);
		core[0].get_surface_speed_on_test(in obj_point_0, in translation, in rotation, ref world_speed0);

		rotation.set(in rot_speed[1]);
		translation.set(in trans_speed[1]);
		core[1].get_surface_speed_on_test(in obj_point_1, in translation, in rotation, ref world_speed1);

		IVP_U_Float_Point rel_speed_world = default;
		rel_speed_world.subtract(in world_speed1, in world_speed0);

		IVP_DOUBLE dist_velocity = rel_speed_world.dot_product(in diff_vec_world);
		if (panic_mode == IVP_TRUE)
		{
			if (dist_velocity > 0.0f)
			{
				dist_velocity = 0.0f;
			}
		}

		IVP_DOUBLE desired_velo_change =
			this.rescue_speed_impact_solver - dist_velocity;

		if (desired_velo_change < 0.0f)
		{
			return;
		}

		IVP_U_Float_Point push_vec_obj = default;
		IVP_U_Float_Point push_vec_world = default;
		IVP_U_Float_Point rotation_vec = default;
		IVP_U_Float_Point translation_vec = default;
		IVP_U_Float_Point speed_change_vec = default;
		IVP_DOUBLE speed_change_scalar = 0.0f;

		push_vec_world.set(in diff_vec_world);
		scoped ref IVP_U_Matrix mat = ref Unsafe.NullRef<IVP_U_Matrix>();

		if (core[1].physical_unmoveable == IVP_FALSE)
		{
			mat = ref m_world_f_core(1);
			mat.vimult3(in push_vec_world, ref push_vec_obj);

			core[1].test_push_core(in obj_point_1, in push_vec_obj, in push_vec_world, ref translation_vec, ref rotation_vec);
			core[1].get_surface_speed_on_test(in obj_point_1, in translation_vec, in rotation_vec, ref speed_change_vec);
			speed_change_scalar += push_vec_world.dot_product(in speed_change_vec);
		}

		if (core[0].physical_unmoveable == IVP_FALSE)
		{
			mat = ref m_world_f_core(0);
			push_vec_world.mult(-1.0f);
			mat.vimult3(in push_vec_world, ref push_vec_obj);

			core[0].test_push_core(in obj_point_0, in push_vec_obj, in push_vec_world, ref translation_vec, ref rotation_vec);
			core[0].get_surface_speed_on_test(in obj_point_0, in translation_vec, in rotation_vec, ref speed_change_vec);
			speed_change_scalar += push_vec_world.dot_product(in speed_change_vec);
		}

		IVP_DOUBLE resulting_push = desired_velo_change / (speed_change_scalar + 1e-15f);
		if (resulting_push < 0.0f)
		{
			return;
		}

		IVP_U_Float_Point obj_push = default, world_push = default;

		if (core[0].physical_unmoveable == IVP_FALSE)
		{
			mat = ref m_world_f_core(0);
			world_push.set_multiple(in diff_vec_world, -resulting_push);
			mat.vimult3(in world_push, ref obj_push);
			core[0].test_push_core(in obj_point_0, in obj_push, in world_push, ref trans_speed_change[0], ref rot_speed_change[0]);
			rot_speed[0].add(in rot_speed_change[0]);
			trans_speed[0].add(in trans_speed_change[0]);
		}

		if (core[1].physical_unmoveable == IVP_FALSE)
		{
			mat = ref m_world_f_core(1);
			world_push.set_multiple(in diff_vec_world, resulting_push);
			mat.vimult3(in world_push, ref obj_push);
			core[1].test_push_core(in obj_point_1, in obj_push, in world_push, ref trans_speed_change[1], ref rot_speed_change[1]);
			rot_speed[1].add(in rot_speed_change[1]);
			trans_speed[1].add(in trans_speed_change[1]);
		}
	}

	public void do_impact(Span<IVP_Core> pushed_cores, IVP_BOOL allow_delaying, int pushes_while_system, IVP_FLOAT rescue_speed_addon)
	{

		IVP_DOUBLE virtual_speed, give_back_speed = 0.0f, speed_before;
		IVP_DOUBLE used_conservation;

		used_conservation = 1.0f - (1.0f / (pushes_while_system * IVP_INV_HALF_CONSERVATION_STEPS + 1.0f))
			* (1.0f - percent_energy_conservation);

		this.rescue_speed_impact_solver = (IVP_FLOAT)(ivp_mindist_settings.min_vertical_speed_at_collision + rescue_speed_addon) * IVP_SAFETY_FACTOR_FOR_DELAY;

		delaying_is_allowed = allow_delaying;
		pushed_cores[0] = core[0];
		pushed_cores[1] = core[1];

		core[0].environment.get_statistic_manager().impact_counter++;

		m_world_f_core_0 = ref core[0].m_world_f_core_last_psi;
		m_world_f_core_1 = ref core[1].m_world_f_core_last_psi;

		IVP_DOUBLE mass0, mass1;
		mass0 = core[0].get_mass();
		mass1 = core[1].get_mass();
		if (core[0].physical_unmoveable != IVP_FALSE || core[0].pinned != IVP_FALSE)
		{
			mass0 = mass1 * 10000000.0f;
		}

		if (core[1].physical_unmoveable != IVP_FALSE || core[1].pinned != IVP_FALSE)
		{
			mass1 = mass0 * 10000000.0f;
		}

		rot_speed[0].add(in core[0].rot_speed, in core[0].rot_speed_change);
		trans_speed[0].add(in core[0].speed, in core[0].speed_change);
		rot_speed[1].add(in core[1].rot_speed, in core[1].rot_speed_change);
		trans_speed[1].add(in core[1].speed, in core[1].speed_change);

		energy_deformation = 0.0f;

		this.get_relative_speed_vector();
		speed.set(in relative_world_speed);

		int push_counter = 0;

		IVP_DOUBLE impulse = this.estimate_push_impulse() * 0.1f;

		IVP_DOUBLE speed_parallel_mindist = relative_world_speed.dot_product(in surf_normal);

		if (speed_parallel_mindist > -IMPACT_EPS)
		{
			IVP_U_Float_Point push_dir = default; push_dir.set_negative(in surf_normal);
			do_rescue_push(ref push_dir, IVP_TRUE);

			if (pushes_while_system > 10)
			{
				delaying_is_allowed = IVP_FALSE;
			}
			goto delaying_test;
		}

		this.get_world_push_direction();

		integral_pushes_world.set_to_zero();
		virtual_speed = -surf_normal.dot_product(in relative_world_speed);
		speed_before = virtual_speed;

		give_back_speed = virtual_speed * IVP_Inline_Math.ivp_sqrtf(used_conservation);
		give_back_speed += IVP_SPEED_ADDON_SYSTEM_IMPACT * IVP_Inline_Math.ivp_sqrtf((IVP_DOUBLE)pushes_while_system);

		while ((virtual_speed > 0.0f) && (push_counter < 100))
		{
			push_counter++;
			do_push(impulse);
			get_relative_speed_vector();
			virtual_speed = -surf_normal.dot_product(in relative_world_speed);
			get_world_push_direction();
		}

		give_back_speed += virtual_speed;
		world_push_direction.set_multiple(in surf_normal, -1.0f);
		if ((give_back_speed > 0.0f) && (push_counter != 100))
		{
			do_push(1);
			get_relative_speed_vector();
			IVP_DOUBLE speed_test = surf_normal.dot_product(in relative_world_speed);
			IVP_DOUBLE speed_diff = speed_test + virtual_speed;
			IVP_DOUBLE target_push;
			if (IVP_Inline_Math.fabsd(speed_diff) > IMPACT_EPS)
			{
				target_push = give_back_speed / (speed_diff);
			}
			else
			{
				target_push = 0.0f;
			}
			undo_push();
			do_push(target_push);
		}

		do_rescue_push(ref world_push_direction, IVP_FALSE);

	delaying_test:

		core[0].clip_velocity(ref trans_speed[0], ref rot_speed[0]);
		core[1].clip_velocity(ref trans_speed[1], ref rot_speed[1]);

		delay_decision(pushed_cores);

		if ((core[0].temporarily_unmovable | core[1].temporarily_unmovable) != IVP_FALSE)
		{
			core[0].environment.get_statistic_manager().impact_unmov++;

			{
				IVP_Core c = core[0];
				c.temporarily_unmovable = (IVP_BOOL)(1 - (int)c.physical_unmoveable);
				c.speed_change.add(in c.speed);
				c.rot_speed_change.add(in c.rot_speed);
				c.speed.set_to_zero();
				c.rot_speed.set_to_zero();
				pushed_cores[0] = c;
			}
			{
				IVP_Core c = core[1];
				c.temporarily_unmovable = (IVP_BOOL)(1 - (int)c.physical_unmoveable);
				c.speed_change.add(in c.speed);
				c.rot_speed_change.add(in c.rot_speed);
				c.speed.set_to_zero();
				c.rot_speed.set_to_zero();
				pushed_cores[1] = c;
			}
		}

		return;
	}

	private void delay_decision(Span<IVP_Core> pushed_cores)
	{
		core[0].impacts_since_last_PSI = (short)(core[0].impacts_since_last_PSI + (1 - (int)core[0].physical_unmoveable));
		core[1].impacts_since_last_PSI = (short)(core[1].impacts_since_last_PSI + (1 - (int)core[1].physical_unmoveable));

		if (delaying_is_allowed != IVP_FALSE)
		{
			int try_to_delay_core;
			int other_core;

			if (virt_mass[0] > virt_mass[1])
			{
				try_to_delay_core = 0;
				other_core = 1;
			}
			else
			{
				try_to_delay_core = 1;
				other_core = 0;
			}

			if (pushed_cores[try_to_delay_core].physical_unmoveable != IVP_FALSE)
			{
				goto no_delaying;
			}

			IVP_U_Float_Point delayer_trans_speed = default, delayer_rot_speed = default;
			IVP_U_Float_Point other_trans_speed = default, other_rot_speed = default;

			other_rot_speed.set(in rot_speed[other_core]);
			other_trans_speed.set(in trans_speed[other_core]);
			delayer_rot_speed.set(in core[try_to_delay_core].rot_speed);
			delayer_trans_speed.set(in core[try_to_delay_core].speed);

			IVP_DOUBLE closing_speed;
			{
				IVP_U_Float_Point rel_world_speed = default;
				IVP_Core.get_diff_surface_speed_of_two_cores_on_test(core[try_to_delay_core], core[other_core],
					in obj_point(try_to_delay_core), in obj_point(other_core),
					in delayer_trans_speed, in delayer_rot_speed,
					in other_trans_speed, in other_rot_speed,
					ref rel_world_speed);
				closing_speed = rel_world_speed.dot_product(in surf_normal);
				if (try_to_delay_core != 0)
				{
					closing_speed *= -1.0f;
				}
			}

			if (closing_speed < -this.rescue_speed_impact_solver * 1.0f / IVP_SAFETY_FACTOR_FOR_DELAY)
			{
				core[0].environment.get_statistic_manager().impact_delayed_counter++;
				pushed_cores[try_to_delay_core] = null;
				clear_change_values_cores();
				confirm_impact(1 - try_to_delay_core);
				delay_of_impact(try_to_delay_core);
				core[try_to_delay_core].impacts_since_last_PSI--;
				return;
			}
			else
			{
				goto no_delaying;
			}
		}
	no_delaying:
		clear_change_values_cores();
		confirm_impact(0);
		confirm_impact(1);
	}

	private void delay_of_impact(int delayed_core_nr)
	{
		IVP_Core c = core[delayed_core_nr];
		c.speed_change.subtract(in trans_speed[delayed_core_nr], in c.speed);
		c.rot_speed_change.subtract(in rot_speed[delayed_core_nr], in c.rot_speed);
	}

	private void clear_change_values_cores()
	{
		core[0].rot_speed_change.set_to_zero();
		core[0].speed_change.set_to_zero();
		core[1].rot_speed_change.set_to_zero();
		core[1].speed_change.set_to_zero();
	}

	private void do_push(IVP_FLOAT impulse_val)
	{
		IVP_U_Float_Point obj_push = default;
		IVP_U_Float_Point world_push = default;

		world_push.set(in world_push_direction);

		world_push.mult(impulse_val);

		if (core[0].physical_unmoveable == IVP_FALSE)
		{
			m_world_f_core_0.inline_vimult3(in world_push, ref obj_push);
			core[0].test_push_core(in obj_point_0, in obj_push, in world_push, ref trans_speed_change[0], ref rot_speed_change[0]);
			rot_speed[0].add(in rot_speed_change[0]);
			trans_speed[0].add(in trans_speed_change[0]);
		}

		if (core[1].physical_unmoveable == IVP_FALSE)
		{
			world_push.mult(-1.0f);
			m_world_f_core_1.inline_vimult3(in world_push, ref obj_push);
			core[1].test_push_core(in obj_point_1, in obj_push, in world_push, ref trans_speed_change[1], ref rot_speed_change[1]);
			rot_speed[1].add(in rot_speed_change[1]);
			trans_speed[1].add(in trans_speed_change[1]);
		}
	}

	private void calc_virt_masses_impact_solver(in IVP_U_Float_Point world_direction_normal)
	{
		int i;
		IVP_U_Float_Point direction_world = default;
		direction_world.set(in world_direction_normal);
		for (i = 1; i >= 0; i--)
		{
			IVP_U_Float_Point direction_obj = default;
			m_world_f_core(i).vimult3(in direction_world, ref direction_obj);
			this.virt_mass[i] = core[i].calc_correct_virt_mass(in obj_point(i), in direction_obj, in direction_world);
			direction_world.mult(-1.0f);
		}

		if (core[0].physical_unmoveable != IVP_FALSE)
		{
			virt_mass[0] = virt_mass[1] * 100000.0f;
		}
		if (core[1].physical_unmoveable != IVP_FALSE)
		{
			virt_mass[1] = virt_mass[0] * 100000.0f;
		}
	}

	private IVP_FLOAT estimate_push_impulse()
	{

		calc_virt_masses_impact_solver(in surf_normal);

		IVP_DOUBLE push_v0, push_v1;
		push_v0 = 0.0f;

		push_v1 = -relative_world_speed.dot_product(in surf_normal);

		IVP_DOUBLE u0, u1;
		IVP_DOUBLE div_masses = 1.0f / (virt_mass[0] + virt_mass[1]);

		u0 = (2.0f * virt_mass[1] * push_v1 + push_v0 * (virt_mass[0] - virt_mass[1]));
		u1 = (2.0f * virt_mass[0] * push_v0 + push_v1 * (virt_mass[1] - virt_mass[0]));
		u0 *= div_masses;
		u1 *= div_masses;

		IVP_DOUBLE diff_v0 = u0 - push_v0;

		return (diff_v0 * virt_mass[0]);
	}

	internal void get_cos_sin_for_impact(IVP_FLOAT friction_val, IVP_FLOAT percent_energy_conservation, scoped ref IVP_FLOAT cos_val, scoped ref IVP_FLOAT sin_val)
	{
		IVP_DOUBLE impact_fri_fact = friction_val * (1.0f + IVP_Inline_Math.ivp_sqrtf(percent_energy_conservation));
		IVP_DOUBLE fri_angle = IVP_Inline_Math.atand(impact_fri_fact);
		IVP_DOUBLE c = IVP_Inline_Math.approx5_cos(fri_angle);
		cos_val = c;
		sin_val = c * impact_fri_fact;
	}

	public void get_world_direction_second_friction(IVP_Contact_Point cp)
	{
		IVP_Material[] mtl = new IVP_Material[2];
		cp.get_material_info(mtl);

		ref IVP_U_Float_Point ret_second_friction_vec = ref world_direction_second_friction;

		IVP_BOOL use_second_friction = IVP_FALSE;

		int i;
		for (i = 0; i < 2; i++)
		{
			if (mtl[i].second_friction_x_enabled != IVP_FALSE)
			{
				IVP_U_Float_Point x_direction = default;
				IVP_Core i_core = cp.get_synapse(i).l_obj.friction_core;
				ref IVP_U_Matrix mat = ref i_core.m_world_f_core_last_psi;
				mat.get_col(IVP_INDEX_X, ref x_direction);
				ref IVP_U_Float_Point surf_normal = ref cp.tmp_contact_info.surf_normal;

				IVP_U_Float_Point x_in_surface = default;
				x_in_surface.set_orthogonal_part(in x_direction, in surf_normal);

				IVP_DOUBLE relevance_factor = x_in_surface.real_length();
				IVP_DOUBLE second_friction_val = mtl[i].get_second_friction_factor();
				IVP_DOUBLE other_factor = mtl[1 - i].get_friction_factor();
				IVP_DOUBLE using_friction = other_factor * second_friction_val;
				IVP_DOUBLE difference_in_friction = cp.real_friction_factor - using_friction;
				IVP_FLOAT effective_friction_second = cp.real_friction_factor - difference_in_friction * relevance_factor;

				if (relevance_factor < P_DOUBLE_EPS)
				{
					continue;
				}
				use_second_friction = IVP_TRUE;
				x_in_surface.normize();
				ret_second_friction_vec.set(in x_in_surface);

				IVP_FLOAT dummy_cos = 0.0f;
				get_cos_sin_for_impact(effective_friction_second, (IVP_FLOAT)percent_energy_conservation, ref dummy_cos, ref sin_second_friction);
			}
		}
		two_friction_values = use_second_friction;
	}
}

public partial class IVP_Impact_Solver_Long_Term
{
	public static void do_impact_of_two_objects(IVP_Mindist mindist, IVP_Real_Object obj0, IVP_Real_Object obj1)
	{

		IVP_Friction_System affected_friction_system = null;
		IVP_BOOL having_new_dist = IVP_FALSE;

		IVP_Core core0 = obj0.get_core();
		IVP_Core core1 = obj1.get_core();
		IVP_Simulation_Unit sim_u;
		if (obj0.get_movement_state() >= IVP_MT_NOT_SIM)
		{
			sim_u = core0.sim_unit_of_core;
		}
		else
		{
			sim_u = core1.sim_unit_of_core;
		}

		IVP_Contact_Point my_fr_dist = mindist.try_to_generate_managed_friction(ref affected_friction_system, ref having_new_dist, sim_u, IVP_TRUE);
		IVP_Impact_Solver_Long_Term imp_solve = my_fr_dist.tmp_contact_info;

		IVP_Time now_time = default, last_time = default;
		IVP_Friction_Core_Pair pair = affected_friction_system.find_pair_of_cores(core0, core1);
		now_time = mindist.get_environment().get_current_time();
		last_time = pair.last_impact_time_pair;
		pair.last_impact_time_pair = now_time;
		IVP_Environment env = mindist.get_environment();

		IVP_Core[] impacteers = new IVP_Core[2];

		IVP_FLOAT rescue_val_addon = my_fr_dist.get_rescue_speed_impact(obj0.get_environment());

		IVP_Core energy_core0 = imp_solve.objects[0].get_core();
		IVP_Core energy_core1 = imp_solve.objects[1].get_core();
		IVP_U_Float_Point hp = default;
		IVP_FLOAT mass_before0 = energy_core0.get_mass();
		hp.set_pairwise_mult(in energy_core0.rot_speed, in energy_core0.get_rot_inertia());
		IVP_FLOAT energy_before0 = energy_core0.speed.dot_product(in energy_core0.speed) * mass_before0 * 0.5f;
		energy_before0 += hp.dot_product(in energy_core0.rot_speed) * 0.5f;
		IVP_FLOAT mass_before1 = energy_core1.get_mass();
		hp.set_pairwise_mult(in energy_core1.rot_speed, in energy_core1.get_rot_inertia());
		IVP_FLOAT energy_before1 = energy_core1.speed.dot_product(in energy_core1.speed) * mass_before1 * 0.5f;
		energy_before1 += hp.dot_product(in energy_core1.rot_speed) * 0.5f;

		imp_solve.do_impact_long_term(impacteers, rescue_val_addon, my_fr_dist);

		IVP_U_Float_Point speed_for_callback = default;
		speed_for_callback.set(in imp_solve.speed);
		if (core1.physical_unmoveable != IVP_FALSE)
		{
			speed_for_callback.mult(-1.0f);
		}

		{
			IVP_Impact_System imp_sys = new IVP_Impact_System();
			imp_sys.init_and_solve_impact_system(mindist, affected_friction_system, pair, my_fr_dist);
		}

		IVP_FLOAT mass_after0 = energy_core0.get_mass();
		hp.set_pairwise_mult(in energy_core0.rot_speed, in energy_core0.get_rot_inertia());
		IVP_FLOAT energy_after0 = energy_core0.speed.dot_product(in energy_core0.speed) * mass_after0 * 0.5f;
		energy_after0 += hp.dot_product(in energy_core0.rot_speed) * 0.5f;
		IVP_FLOAT mass_after1 = energy_core1.get_mass();
		hp.set_pairwise_mult(in energy_core1.rot_speed, in energy_core1.get_rot_inertia());
		IVP_FLOAT energy_after1 = energy_core1.speed.dot_product(in energy_core1.speed) * mass_after1 * 0.5f;
		energy_after1 += hp.dot_product(in energy_core1.rot_speed) * 0.5f;
		imp_solve.delta_energy[0] = energy_after0 - energy_before0;
		imp_solve.delta_energy[1] = energy_after1 - energy_before1;

		IVP_Event_Collision event_collision = new IVP_Event_Collision();
		event_collision.d_time_since_last_collision = now_time - last_time;
		event_collision.environment = env;
		event_collision.contact_situation = imp_solve;

		imp_solve.speed.set(in speed_for_callback);
		env.fire_event_post_collision(event_collision);

		{
			if (obj0.flags.collision_listener_exists != 0)
			{
				IVP_Cluster_Manager clus_man = env.get_cluster_manager();
				clus_man.fire_event_post_collision(obj0, event_collision);
			}

			if (obj1.flags.collision_listener_exists != 0)
			{
				IVP_Cluster_Manager clus_man = env.get_cluster_manager();
				clus_man.fire_event_post_collision(obj1, event_collision);
			}
		}
	}

	public void do_impact_long_term(Span<IVP_Core> pushed_cores, IVP_FLOAT rescue_speed_val, IVP_Contact_Point cp)
	{
		scoped IVP_Impact_Solver imp_solver_stack = default;
		IVP_U_Float_Point surf_normal_stack = default;
		if (contact_core[1] == null)
		{
			imp_solver_stack.core[0] = objects[1].get_core();
			imp_solver_stack.core[1] = contact_core[0];

			imp_solver_stack.obj_point_0 = ref contact_point_cs[1];
			imp_solver_stack.obj_point_1 = ref contact_point_cs[0];
			surf_normal_stack.set_negative(in surf_normal);
			imp_solver_stack.surf_normal = ref surf_normal_stack;
		}
		else
		{
			imp_solver_stack.core[0] = contact_core[0];
			if (contact_core[0] == null)
			{
				imp_solver_stack.core[0] = objects[0].get_core();
			}
			imp_solver_stack.core[1] = contact_core[1];
			imp_solver_stack.obj_point_0 = ref contact_point_cs[0];
			imp_solver_stack.obj_point_1 = ref contact_point_cs[1];
			imp_solver_stack.surf_normal = ref surf_normal;
		}
		imp_solver_stack.speed = ref speed;
		imp_solver_stack.percent_energy_conservation = this.impact.percent_energy_conservation;
		imp_solver_stack.two_friction_values = IVP_FALSE;

		if (imp_solver_stack.core[0].car_wheel != null || imp_solver_stack.core[1].car_wheel != null)
		{
			imp_solver_stack.get_cos_sin_for_impact(0.0f, this.impact.percent_energy_conservation, ref imp_solver_stack.cos_friction, ref imp_solver_stack.sin_friction);
		}
		else
		{
			imp_solver_stack.get_cos_sin_for_impact(cp.real_friction_factor, this.impact.percent_energy_conservation, ref imp_solver_stack.cos_friction, ref imp_solver_stack.sin_friction);
			if (cp.two_friction_values != IVP_FALSE)
			{
				imp_solver_stack.get_world_direction_second_friction(cp);
			}
		}
		imp_solver_stack.do_impact(pushed_cores, IVP_TRUE, impacts_while_system, rescue_speed_val);
	}
}

public partial class IVP_Contact_Point
{
	public void get_material_info(Span<IVP_Material> mtl)
	{
		int k;
		for (k = 0; k < 2; k++)
		{
			int mat_index = this.get_synapse(k).get_material_index();
			if (mat_index == 0)
			{
				mtl[k] = get_synapse(k).get_object().l_default_material;
			}
			else
			{
				IVP_Environment env = get_synapse(0).get_object().get_environment();
				mtl[k] = env.get_material_manager().get_material_by_index(in Unsafe.NullRef<IVP_U_Point>(), mat_index);
			}
		}
	}

	internal unsafe void read_materials_for_contact_situation(IVP_Impact_Solver_Long_Term info)
	{
		IVP_Real_Object obj0, obj1;
		obj0 = get_synapse(0).get_object();
		obj1 = get_synapse(1).get_object();

		get_material_info(info.materials);

		IVP_Environment env = obj0.get_environment();

		info.objects[0] = obj0;
		info.objects[1] = obj1;

		info.compact_edges[0] = get_synapse(0).edge;
		info.compact_edges[1] = get_synapse(1).edge;

		IVP_Material_Manager mtlm = env.get_material_manager();

		info.impact.percent_energy_conservation = mtlm.get_elasticity(info);

		this.real_friction_factor = mtlm.get_friction_factor(info);
	}

	private IVP_FLOAT get_rot_speed_uncertainty()
	{
		IVP_FLOAT rot_uncertainty = 0.0f;
		int i;
		for (i = 0; i < 2; i++)
		{
			IVP_Core my_core = tmp_contact_info.contact_core[i];
			if (my_core != null)
			{
				IVP_Synapse_Friction my_syn = this.get_synapse(i);
				if (my_syn.get_status() != IVP_ST_BALL)
				{

					IVP_DOUBLE tan_quad = my_core.rot_speed.quad_length() * 1.0f / IVP_COLL_DETECT_MIN_INV_TIME * 1.0f / IVP_COLL_DETECT_MIN_INV_TIME;

					IVP_DOUBLE max_tan_quad = IVP_ROT_MAX_UNCERTAINTY * IVP_ROT_MAX_UNCERTAINTY;
					if (tan_quad > max_tan_quad)
					{
						tan_quad = max_tan_quad;
					}
					IVP_DOUBLE alpha = IVP_Inline_Math.ivp_sqrtf(tan_quad);
					IVP_DOUBLE uncertain_way = (1.0f - IVP_Inline_Math.cosd(alpha)) * my_core.upper_limit_radius;

					IVP_DOUBLE uncertain_speed = uncertain_way * my_core.environment.get_inv_delta_PSI_time();

					rot_uncertainty = rot_uncertainty + uncertain_speed;
				}
			}
		}
		return rot_uncertainty;
	}

	internal IVP_FLOAT get_rescue_speed_impact(IVP_Environment env)
	{
		IVP_DOUBLE resc_val = 0.0f;
		IVP_DOUBLE penetration_len = get_gap_length();
		if (penetration_len < ivp_mindist_settings.min_coll_dists)
		{
			resc_val = (ivp_mindist_settings.min_coll_dists - penetration_len) * env.get_inv_delta_PSI_time();
		}
		else
		{
			this.tmp_contact_info.impact.rescue_speed_addon = 0.0f;
		}
		IVP_DOUBLE rot_uncertainty = this.get_rot_speed_uncertainty();
		resc_val += rot_uncertainty;

		return 2.0f * resc_val;
	}

	internal void calc_coll_distance()
	{
		IVP_Impact_Solver_Long_Term info = tmp_contact_info;

		info.coll_time_is_valid = IVP_TRUE;

		if (get_gap_length() > ivp_mindist_settings.max_distance_for_impact_system)
		{
			info.impact.distance_reached_in_time = 1E20f;
			return;
		}
		IVP_Environment env = get_synapse(0).get_object().get_environment();

		info.impact.rescue_speed_addon = this.get_rescue_speed_impact(env);
		IVP_DOUBLE closing_speed = info.get_closing_speed();
		info.impact.distance_reached_in_time = get_gap_length() - (closing_speed + info.impact.rescue_speed_addon * 0.5f) * env.get_delta_PSI_time();
	}
}

public partial class IVP_Impact_System
{
	private void impact_system_check_start_pair(IVP_Friction_Core_Pair start_pair, IVP_Contact_Point mdfr)
	{
		for (int i = start_pair.fr_dists.len() - 1; i >= 0; i--)
		{
			IVP_Contact_Point my_dist = start_pair.fr_dists.element_at(i);
			if (mdfr != my_dist)
			{
				my_dist.recalc_friction_s_vals();
				IVP_Impact_Solver_Long_Term info = my_dist.tmp_contact_info;
				my_dist.read_materials_for_contact_situation(info);
				if (info.friction_is_broken == IVP_TRUE)
				{
					associated_fs_system.delete_friction_distance(my_dist);
				}
			}
		}
	}

	public void init_and_solve_impact_system(IVP_Mindist mindist, IVP_Friction_System fs_system, IVP_Friction_Core_Pair start_pair, IVP_Contact_Point start_fr_dist)
	{
		IVP_Core start_core0 = start_fr_dist.get_synapse(0).get_object().get_core();
		IVP_Core start_core1 = start_fr_dist.get_synapse(1).get_object().get_core();

		sum_of_pushes = 0;
		associated_fs_system = fs_system;
		l_environment = start_pair.objs[0].environment;

		IVP_Core core0, core1;

		if (start_core0 != null && start_core0.physical_unmoveable == IVP_FALSE && start_core0.pinned == IVP_FALSE)
		{
			add_pushed_core_with_pairs_except(start_core0, start_pair);
		}

		core0 = start_pair.objs[0];
		if (core0.physical_unmoveable == IVP_FALSE && core0.pinned == IVP_FALSE)
		{
			add_known_core_to_impact_system(core0);
		}

		if (start_core1 != null && start_core1.physical_unmoveable == IVP_FALSE && start_core1.pinned == IVP_FALSE)
		{
			add_pushed_core_with_pairs_except(start_core1, start_pair);
		}

		core1 = start_pair.objs[1];
		if (core1.physical_unmoveable == IVP_FALSE && core1.pinned == IVP_FALSE)
		{
			add_known_core_to_impact_system(core1);
		}

		add_pair_to_impact_system(start_pair);
		impact_system_check_start_pair(start_pair, start_fr_dist);

		int impact_sys_counter = 0;
		while (test_loop_all_pairs() == IVP_TRUE)
		{
			impact_sys_counter++;
			sum_of_pushes++;
			if (sum_of_pushes > MAXIMUM_SYSTEM_PUSH_NUMBER)
			{
				mindist.Delete();
				break;
			}
		}
		l_environment.get_statistic_manager().impact_sum_sys += impact_sys_counter + 1;

		recalc_all_affected_cores();
	}

	private void add_pair_to_impact_system(IVP_Friction_Core_Pair new_pair)
	{
		i_s_pairs.add(new_pair);
	}

	private void synchronize_core_for_impact_system(IVP_Core new_core)
	{
		if (IVP_MTIS_SIMULATED(new_core.movement_state))
		{
			new_core.synchronize_with_rot_z();
		}
	}

	private void add_pushed_core_with_pairs_except(IVP_Core new_core, IVP_Friction_Core_Pair start_pair)
	{
		add_pushed_core_to_impact_system(new_core);

		for (int i = associated_fs_system.fr_pairs_of_objs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair fr_pair = associated_fs_system.fr_pairs_of_objs.element_at(i);
			if ((fr_pair.objs[0] == new_core) || (fr_pair.objs[1] == new_core))
			{
				if (fr_pair != start_pair)
				{
					if (pair_is_already_in_system(fr_pair) == IVP_FALSE)
					{
						if (fr_pair.check_all_fr_mindists_to_be_valid(this.associated_fs_system) > 0)
						{
							add_pair_to_impact_system(fr_pair);
						}
					}
				}
			}
		}
	}

	private IVP_BOOL pair_is_already_in_system(IVP_Friction_Core_Pair test_pair)
	{
		for (int i = i_s_pairs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair my_pair = i_s_pairs.element_at(i);
			if (my_pair == test_pair)
			{
				return IVP_TRUE;
			}
		}
		return IVP_FALSE;
	}

	private IVP_BOOL test_loop_all_pairs()
	{
		IVP_Contact_Point worst_impact_dist = null;
		IVP_Friction_Core_Pair associated_pair = null;
		IVP_DOUBLE smallest_distance = ivp_mindist_settings.minimum_friction_dist;
		IVP_DOUBLE rescue_speed_addon = 0.0f;
		for (int i = i_s_pairs.len() - 1; i >= 0; i--)
		{
			IVP_Friction_Core_Pair my_pair = i_s_pairs.element_at(i);
			int unmov0, unmov1;
			unmov0 = (int)my_pair.objs[0].physical_unmoveable | (int)my_pair.objs[0].temporarily_unmovable;
			unmov1 = (int)my_pair.objs[1].physical_unmoveable | (int)my_pair.objs[1].temporarily_unmovable;
			if ((unmov0 & unmov1) != 0)
			{
				continue;
			}
			for (int k = my_pair.fr_dists.len() - 1; k >= 0; k--)
			{
				IVP_Contact_Point my_fr = my_pair.fr_dists.element_at(k);
				if (my_fr.tmp_contact_info.coll_time_is_valid == IVP_TRUE)
				{
				}
				else
				{
					l_environment.get_statistic_manager().impact_coll_checks++;
					my_fr.calc_coll_distance();
				}
				if (my_fr.tmp_contact_info.impact.distance_reached_in_time < smallest_distance)
				{
					rescue_speed_addon = my_fr.tmp_contact_info.impact.rescue_speed_addon;
					smallest_distance = my_fr.tmp_contact_info.impact.distance_reached_in_time;
					worst_impact_dist = my_fr;
					associated_pair = my_pair;
				}
			}
		}

		if (worst_impact_dist != null)
		{
			IVP_Core core;
			for (int i = 1; i >= 0; i--)
			{
				core = worst_impact_dist.tmp_contact_info.contact_core[i];
				if (core != null)
				{
					if (core_is_already_known_to_system(core) == IVP_FALSE)
					{
						add_known_core_to_impact_system(core);
						synchronize_core_for_impact_system(core);
					}
				}
			}

			IVP_Core[] impacting_cores = new IVP_Core[2];
			worst_impact_dist.tmp_contact_info.impacts_while_system++;

			worst_impact_dist.tmp_contact_info.do_impact_long_term(impacting_cores, worst_impact_dist.tmp_contact_info.impact.rescue_speed_addon, worst_impact_dist);

			{
				for (int i = 1; i >= 0; i--)
				{
					core = impacting_cores[i];
					if (core != null && core.physical_unmoveable == IVP_FALSE && core.pinned == IVP_FALSE)
					{
						if (core_was_already_pushed_in_system(core) == IVP_FALSE)
						{
							add_pushed_core_with_pairs_except(core, associated_pair);
						}
						else
						{
							invalidate_impact_mindists(core);
						}
					}
				}
			}

			return IVP_TRUE;
		}
		else
		{
			return IVP_FALSE;
		}
	}

	private void invalidate_impact_mindists(IVP_Core my_core)
	{
		IVP_Friction_Info_For_Core my_info = my_core.get_friction_info(associated_fs_system);
		for (int i = my_info.friction_springs.len() - 1; i >= 0; i--)
		{
			IVP_Contact_Point my_dist = my_info.friction_springs.element_at(i);
			my_dist.tmp_contact_info.coll_time_is_valid = IVP_FALSE;
		}
	}

	private void recalc_all_affected_cores()
	{
		{
			for (int j = i_s_known_cores.len() - 1; j >= 0; j--)
			{
				IVP_Core my_core2 = i_s_known_cores.element_at(j);
				if (core_was_already_pushed_in_system(my_core2) == IVP_FALSE)
				{
					my_core2.undo_synchronize_rot_z();
				}
				my_core2.tmp_null.old_sync_info = null;
			}
		}
		{
			IVP_DOUBLE delta_time_till_next_PSI = l_environment.get_next_PSI_time() - l_environment.get_current_time();
			IVP_Vector_of_Hull_Managers_256 active_hull_managers = new IVP_Vector_of_Hull_Managers_256();

			for (int k = i_s_pushed_cores.len() - 1; k >= 0; k--)
			{
				IVP_Core my_core = i_s_pushed_cores.element_at(k);
				if (my_core.physical_unmoveable == IVP_FALSE)
				{
					IVP_Event_Sim es = new IVP_Event_Sim(l_environment, delta_time_till_next_PSI);
					IVP_Calc_Next_PSI_Solver nps = new IVP_Calc_Next_PSI_Solver(my_core);
					nps.calc_next_PSI_matrix(es, active_hull_managers);
					my_core.tmp_null.old_sync_info = null;
					invalidate_impact_mindists(my_core);
				}
			}
			IVP_Calc_Next_PSI_Solver.commit_all_hull_managers(l_environment, active_hull_managers);
		}
		{
			for (int k = i_s_pushed_cores.len() - 1; k >= 0; k--)
			{
				IVP_Core my_core = i_s_pushed_cores.element_at(k);
				if (my_core.physical_unmoveable == IVP_FALSE)
				{
					my_core.update_exact_mindist_events_of_core();
				}
			}
		}
	}
}
