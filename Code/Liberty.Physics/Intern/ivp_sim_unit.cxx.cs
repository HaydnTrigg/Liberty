
using System;
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public partial class IVP_Simulation_Unit
{
	public void sim_unit_calc_redundants()
	{
		for (int i = sim_unit_cores.len() - 1; i >= 0; i--)
		{
			IVP_Core my_core = sim_unit_cores.element_at(i);

			for (int k = my_core.controllers_of_core.len() - 1; k >= 0; k--)
			{
				IVP_Controller my_controller = my_core.controllers_of_core.element_at(k);
				if (this.controller_is_known_to_sim_unit(my_controller) == IVP_FALSE)
				{
					this.add_controller_unit_sim(my_controller);
				}
				this.add_controlled_core_for_controller(my_controller, my_core);
			}
		}
		sim_unit_sort_controllers();
	}

	public IVP_BOOL controller_is_known_to_sim_unit(IVP_Controller my_controller)
	{
		int i;
		for (i = controller_cores.len() - 1; i >= 0; i--)
		{
			if (controller_cores.element_at(i).l_controller == my_controller)
			{
				return IVP_TRUE;
			}
		}
		return IVP_FALSE;
	}

	public void add_controlled_core_for_controller(IVP_Controller cntrl, IVP_Core my_core)
	{
		int i;
		for (i = controller_cores.len() - 1; i >= 0; i--)
		{
			if (controller_cores.element_at(i).l_controller == cntrl)
			{
				break;
			}
		}
		controller_cores.element_at(i).cores_controlled_by.add(my_core);
	}

	public void add_controller_unit_sim(IVP_Controller new_cntrl)
	{
		IVP_Sim_Unit_Controller_Core_List core_list = new IVP_Sim_Unit_Controller_Core_List();
		core_list.l_controller = new_cntrl;
		controller_cores.add(core_list);
	}

	public void split_sim_unit(IVP_Core split_father)
	{
		IVP_Core my_core;
		IVP_Core next_split_father = null;
		IVP_BOOL next_split_necessary = IVP_FALSE;
		IVP_Simulation_Unit split_new_unit = new IVP_Simulation_Unit();
		split_new_unit.sim_unit_movement_type = IVP_MT_MOVING;
		IVP_Sim_Units_Manager s_man;
		s_man = split_father.environment.get_sim_units_manager();
		s_man.add_sim_unit_to_manager(split_new_unit);

		int i;
		for (i = 0; i < sim_unit_cores.len(); i++)
		{
			my_core = sim_unit_cores.element_at(i);
			IVP_Core test_core = my_core.union_find_get_father();
			if (test_core != split_father)
			{
				if (next_split_father != null)
				{
					if (test_core != next_split_father)
					{
						next_split_necessary = IVP_TRUE;
					}
				}
				else
				{
					next_split_father = test_core;
				}
			}
			else
			{
				sim_unit_cores.remove_at(i);
				i--;
				split_new_unit.sim_unit_cores.add(my_core);
				my_core.sim_unit_of_core = split_new_unit;
			}
		}

		split_new_unit.sim_unit_calc_redundants();
		if (next_split_necessary == IVP_TRUE)
		{
			this.split_sim_unit(next_split_father);
		}
	}

	public void perform_test_and_split()
	{
		IVP_Core father = sim_unit_union_find_test();
		if (father != null)
		{
			this.clean_sim_unit();
			split_sim_unit(father);
			this.sim_unit_calc_redundants();
		}
	}

	public IVP_Core sim_unit_union_find_test()
	{
		IVP_Core my_core;
		for (int i = sim_unit_cores.len() - 1; i >= 0; i--)
		{
			my_core = sim_unit_cores.element_at(i);
			my_core.tmp.union_find_father = null;
		}

		for (int i2 = controller_cores.len() - 1; i2 >= 0; i2--)
		{
			IVP_Controller my_controller = controller_cores.element_at(i2).l_controller;
			IVP_U_Vector<IVP_Core> list_of_cores;
			list_of_cores = my_controller.get_associated_controlled_cores();
			int j;
			j = list_of_cores.len() - 1;
			if (j >= 0)
			{
				IVP_Core father_core = list_of_cores.element_at(0).union_find_get_father();
				for (; j >= 0; j--)
				{
					IVP_Core test_core = list_of_cores.element_at(j);
					IVP_Core test_father = test_core.union_find_get_father();
					if (father_core != test_father)
					{
						test_father.tmp.union_find_father = father_core;
					}
				}
			}
		}

		IVP_Core first_father = this.sim_unit_cores.element_at(0).union_find_get_father();

		{
			int j;
			for (j = 0; j < sim_unit_cores.len(); j++)
			{
				IVP_Core obj = sim_unit_cores.element_at(j);
				IVP_Core test_father = obj.union_find_get_father();
				if (test_father != first_father)
				{
					return test_father;
				}
			}
		}
		return null;
	}

	public void clean_sim_unit()
	{
		int i;
		for (i = controller_cores.len() - 1; i >= 0; i--)
		{
			IVP_Sim_Unit_Controller_Core_List c_info = controller_cores.element_at(i);
		}
		controller_cores.clear();
	}

	public void throw_cores_into_my_sim_unit(IVP_Simulation_Unit second_unit)
	{
		IVP_Environment env = null;
		int i;
		for (i = 0; i < second_unit.sim_unit_cores.len(); i++)
		{
			IVP_Core my_core = second_unit.sim_unit_cores.element_at(i);
			this.add_sim_unit_core(my_core);
			env = my_core.environment;
			my_core.sim_unit_of_core = this;
		}

		env.get_sim_units_manager().rem_sim_unit_from_manager(second_unit);
	}

	public void fusion_simulation_unities(IVP_Simulation_Unit second_unit)
	{
		this.clean_sim_unit();

		throw_cores_into_my_sim_unit(second_unit);

		this.sim_unit_calc_redundants();
	}

	public int get_pos_of_controller(IVP_Controller contr)
	{
		int i;
		for (i = controller_cores.len() - 1; i >= 0; i--)
		{
			if (controller_cores.element_at(i).l_controller == contr)
			{
				break;
			}
		}
		return i;
	}

	public void sim_unit_remove_core(IVP_Core del_core)
	{
		rem_sim_unit_core(del_core);
		int i;
		for (i = del_core.controllers_of_core.len() - 1; i >= 0; i--)
		{
			IVP_Controller my_controller = del_core.controllers_of_core.element_at(i);
			int pos = get_pos_of_controller(my_controller);
			IVP_Sim_Unit_Controller_Core_List c_info = controller_cores.element_at(pos);
			c_info.cores_controlled_by.remove(del_core);
			if (c_info.cores_controlled_by.len() == 0)
			{
				rem_sim_unit_controller(my_controller);
			}
		}
		if (sim_unit_cores.len() == 0)
		{
			del_core.environment.get_sim_units_manager().rem_sim_unit_from_manager(this);
			this.Delete();
		}
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		this.clean_sim_unit();
		;
	}

	public IVP_Simulation_Unit()
	{
		union_find_needed_for_sim_unit = IVP_FALSE;
		sim_unit_movement_type = IVP_MT_NOT_SIM;
		sim_unit_just_slowed_down = IVP_FALSE;
		sim_unit_has_fast_objects = IVP_FALSE;
	}

	public void rem_sim_unit_controller(IVP_Controller rem_controller)
	{
		int pos = get_pos_of_controller(rem_controller);

		IVP_Sim_Unit_Controller_Core_List c_info = controller_cores.element_at(pos);
		controller_cores.remove_at(pos);
	}

	public void add_sim_unit_core(IVP_Core add_core)
	{
		sim_unit_cores.add(add_core);
	}

	public void rem_sim_unit_core(IVP_Core del_core)
	{
		sim_unit_cores.remove(del_core);
	}

	public void add_controller_of_core(IVP_Core my_core, IVP_Controller cntrl)
	{
		if (controller_is_known_to_sim_unit(cntrl) != IVP_FALSE)
		{
			;
		}
		else
		{
			add_controller_unit_sim(cntrl);
		}
		add_controlled_core_for_controller(cntrl, my_core);
		this.sim_unit_sort_controllers();
	}

	public void remove_controller_of_core(IVP_Core my_core, IVP_Controller cntrl)
	{
		int pos = get_pos_of_controller(cntrl);
		IVP_Sim_Unit_Controller_Core_List c_info = controller_cores.element_at(pos);
		c_info.cores_controlled_by.remove(my_core);
		if (c_info.cores_controlled_by.len() <= 0)
		{
			controller_cores.remove_at(pos);
		}
	}

	public void sim_unit_sort_controllers()
	{
		int contr_num = controller_cores.len();

		int first = 0;
		while (true)
		{
			int second = first + 1;
			if (second >= contr_num)
			{
				break;
			}
			IVP_CONTROLLER_PRIORITY second_prio = controller_cores.element_at(second).l_controller.get_controller_priority();
			if (controller_cores.element_at(first).l_controller.get_controller_priority() > second_prio)
			{
				sim_unit_exchange_controllers(first, second);
				int test_pos = first;
				while ((test_pos > 0) && (controller_cores.element_at(test_pos - 1).l_controller.get_controller_priority() > second_prio))
				{
					sim_unit_exchange_controllers(test_pos - 1, test_pos);
					test_pos--;
				}
			}
			first = second;
		}
	}

	public void sim_unit_exchange_controllers(int first, int second)
	{
		controller_cores.swap_elems(first, second);
	}

	public void sim_unit_revive_for_simulation(IVP_Environment env)
	{
	revive_all_cores:
		{
			for (int i = sim_unit_cores.len() - 1; i >= 0; i--)
			{
				IVP_Core my_core = sim_unit_cores.element_at(i);
				if (my_core.movement_state >= IVP_MT_NOT_SIM)
				{
					IVP_BOOL fusion_was_done;
					fusion_was_done = my_core.revive_simulation_core();
					if (fusion_was_done == IVP_TRUE)
					{
						goto revive_all_cores;
					}
				}
			}
		}

		if (sim_unit_movement_type == IVP_MT_NOT_SIM)
		{
			env.get_sim_units_manager().rem_sim_unit_from_manager(this);
			sim_unit_movement_type = IVP_MT_MOVING;
			env.get_sim_units_manager().add_sim_unit_to_manager(this);
		}
	}

	public void sim_unit_ensure_cores_movement()
	{
		IVP_Core my_core;
		int i;
		for (i = sim_unit_cores.len() - 1; i >= 0; i--)
		{
			my_core = sim_unit_cores.element_at(i);
			my_core.reset_freeze_check_values();
		}
	}

	public void sim_unit_clear_movement_check_values()
	{
		for (int c = sim_unit_cores.len() - 1; c >= 0; c--)
		{
			IVP_Core core = sim_unit_cores.element_at(c);
			core.reset_freeze_check_values();
		}
	}

	public void do_sim_unit_union_find()
	{
		this.clean_sim_unit();
		this.sim_unit_calc_redundants();
		this.perform_test_and_split();
		this.union_find_needed_for_sim_unit = IVP_FALSE;
	}

	public IVP_BOOL sim_unit_calc_movement_state(IVP_Environment env)
	{
		IVP_Movement_Type whole_sys = IVP_MT_CALM;
		IVP_Time current_time = env.get_current_time();
		for (int c = sim_unit_cores.len() - 1; c >= 0; c--)
		{
			IVP_Core core = sim_unit_cores.element_at(c);
			core.movement_state = core.calc_movement_state(current_time);
			whole_sys = (IVP_Movement_Type)((int)whole_sys & (int)core.movement_state);
		}
		if (whole_sys == IVP_MT_CALM)
		{
			for (int n = sim_unit_cores.len() - 1; n >= 0; n--)
			{
				IVP_Core my_core = sim_unit_cores.element_at(n);
				my_core.freeze_simulation_core();
			}
			env.get_sim_units_manager().rem_sim_unit_from_manager(this);
			this.sim_unit_movement_type = IVP_MT_NOT_SIM;
			env.get_sim_units_manager().add_sim_unit_to_manager(this);
			return IVP_TRUE;
		}
		return IVP_FALSE;
	}

	private void init_moving_core_for_psi(IVP_Core core, in IVP_Time c_time)
	{

		IVP_DOUBLE d_time = c_time - core.time_of_last_psi;

		core.q_world_f_core_next_psi.set_matrix(ref core.m_world_f_core_last_psi);
		core.m_world_f_core_last_psi.vv.add_multiple(in core.pos_world_f_core_last_psi, in core.delta_world_f_core_psis, d_time);
	}

	public void simulate_single_sim_unit_psi(IVP_Event_Sim es, IVP_U_Vector<IVP_Core> touched_cores)
	{
		es.sim_unit = this;
		es.environment.sim_unit_mem.start_memory_transaction();

		int controller_num = controller_cores.len();

		IVP_Time current_time = es.environment.get_current_time();

		int fast_moving_flag = 0;

		float fast_moving_core_p;

		for (int d = sim_unit_cores.len() - 1; d >= 1; d--)
		{
			IVP_Core next_core = sim_unit_cores.element_at(d - 1);

			IVP_Core my_core = sim_unit_cores.element_at(d);
			this.init_moving_core_for_psi(my_core, in current_time);

			my_core.commit_all_async_pushes();
			fast_moving_core_p = IVP_OBJECT_MOVING_FAST * IVP_OBJECT_MOVING_FAST - my_core.speed.quad_length();
			my_core.temporarily_unmovable = IVP_FALSE;
			my_core.impacts_since_last_PSI = 0;
			fast_moving_flag |= BitConverter.SingleToInt32Bits(fast_moving_core_p);
		}

		{
			IVP_Core my_core = sim_unit_cores.element_at(0);
			this.init_moving_core_for_psi(my_core, in current_time);
			my_core.commit_all_async_pushes();
			fast_moving_core_p = IVP_OBJECT_MOVING_FAST * IVP_OBJECT_MOVING_FAST - my_core.speed.quad_length();
			my_core.temporarily_unmovable = IVP_FALSE;
			my_core.impacts_since_last_PSI = 0;
			fast_moving_flag |= BitConverter.SingleToInt32Bits(fast_moving_core_p);
		}

		IVP_BOOL check_movement_state;
		if (fast_moving_flag < 0)
		{
			this.sim_unit_has_fast_objects = IVP_TRUE;
			check_movement_state = es.environment.must_perform_movement_check();
		}
		else
		{
			this.sim_unit_just_slowed_down = this.sim_unit_has_fast_objects;
			if (sim_unit_just_slowed_down != IVP_FALSE)
			{
				this.sim_unit_clear_movement_check_values();
			}
			sim_unit_has_fast_objects = IVP_FALSE;
			check_movement_state = es.environment.must_perform_movement_check();
		}

		for (int j = controller_num - 1; j >= 0; j--)
		{
			IVP_Controller my_controller = controller_cores.element_at(j).l_controller;
			my_controller.do_simulation_controller(es, controller_cores.element_at(j).cores_controlled_by);
		}

		for (int c = sim_unit_cores.len() - 1; c >= 0; c--)
		{
			IVP_Core core = sim_unit_cores.element_at(c);
			core.calc_next_PSI_matrix(touched_cores, es);
		}

		if (check_movement_state == IVP_TRUE)
		{
			this.sim_unit_calc_movement_state(es.environment);
		}

		for (int k = sim_unit_cores.len() - 1; k >= 0; k--)
		{
			IVP_Core my_core = sim_unit_cores.element_at(k);
			for (int c = my_core.objects.len() - 1; c >= 0; c--)
			{
				IVP_Real_Object obj = my_core.objects.element_at(c);
				obj.recalc_invalid_mindists_of_object();
			}
		}

		if (union_find_needed_for_sim_unit != IVP_FALSE)
		{
			do_sim_unit_union_find();
		}
		es.environment.sim_unit_mem.end_memory_transaction();
	}
}

public partial class IVP_Controller_Manager
{
	public void ensure_core_in_simulation(IVP_Core core)
	{
		core.ensure_core_in_simulation_delayed();
	}

	public static void remove_controller_from_environment(IVP_Controller_Dependent cntrl, IVP_BOOL silently)
	{
		IVP_U_Vector<IVP_Core> controlled_cores = cntrl.get_associated_controlled_cores();

		IVP_Simulation_Unit reference_unit = null;
		int i;
		for (i = controlled_cores.len() - 1; i >= 0; i--)
		{
			IVP_Core my_core = controlled_cores.element_at(i);
			my_core.rem_core_controller(cntrl);
			reference_unit = my_core.sim_unit_of_core;
		}
		if (reference_unit != null)
		{
			reference_unit.union_find_needed_for_sim_unit = IVP_TRUE;
			if (silently == IVP_FALSE)
			{
				reference_unit.sim_unit_ensure_in_simulation();
			}
		}
	}

	public void ensure_controller_in_simulation(IVP_Controller_Dependent cntrl)
	{
		IVP_U_Vector<IVP_Core> controlled_cores = cntrl.get_associated_controlled_cores();
		if (controlled_cores.len() > 0)
		{
			controlled_cores.element_at(0).sim_unit_of_core.sim_unit_ensure_in_simulation();
		}
	}

	public static void add_controller_to_core(IVP_Controller_Independent cntrl, IVP_Core core)
	{
		core.add_core_controller(cntrl);
	}

	public static void remove_controller_from_core(IVP_Controller_Independent cntrl, IVP_Core core)
	{
		core.rem_core_controller(cntrl);
	}

	public void announce_controller_to_environment(IVP_Controller_Dependent cntrl)
	{
		IVP_U_Vector<IVP_Core> controlled_cores = cntrl.get_associated_controlled_cores();

		IVP_Simulation_Unit reference_unit = null;
		IVP_BOOL did_fusion = IVP_FALSE;
		IVP_Movement_Type mtype = IVP_MT_NOT_SIM;

		int i;
		for (i = controlled_cores.len() - 1; i >= 0; i--)
		{
			IVP_Core test_core = controlled_cores.element_at(i);
			if (test_core.physical_unmoveable == IVP_FALSE)
			{
				mtype = (IVP_Movement_Type)((int)mtype & (int)test_core.movement_state);
				IVP_Simulation_Unit test_sim_unit = test_core.sim_unit_of_core;
				if (reference_unit != null)
				{
					if (test_sim_unit != reference_unit)
					{
						reference_unit.throw_cores_into_my_sim_unit(test_sim_unit);
						test_sim_unit.Delete(); test_sim_unit = null;
						did_fusion = IVP_TRUE;
					}
				}
				else
				{
					reference_unit = test_sim_unit;
				}

				test_core.add_core_controller(cntrl);
			}
		}

		if (did_fusion == IVP_TRUE)
		{
			reference_unit.clean_sim_unit();
			reference_unit.sim_unit_calc_redundants();
		}

		if (mtype < IVP_MT_NOT_SIM)
		{
			reference_unit.sim_unit_revive_for_simulation(l_environment);
		}
	}
}

public partial class IVP_Core
{
	public void rem_core_controller(IVP_Controller rem_cntrl)
	{
		controllers_of_core.remove(rem_cntrl);
		this.sim_unit_of_core.remove_controller_of_core(this, rem_cntrl);
	}

	public void add_core_controller(IVP_Controller add_cntrl)
	{
		controllers_of_core.add(add_cntrl);
		sim_unit_of_core.add_controller_of_core(this, add_cntrl);
	}
}

public partial class IVP_Sim_Units_Manager
{
	public IVP_Sim_Units_Manager(IVP_Environment env)
	{
		l_environment = env;
		sim_units_slots[0] = null;
		still_slot = null;
		nb = new IVP_Time(9.73f);
		bt = new IVP_Time(0.3f);
	}

	public void add_unit_to_slot(IVP_Simulation_Unit sim_u, ref IVP_Simulation_Unit slot)
	{
		IVP_Simulation_Unit s_u = slot;
		sim_u.next_sim_unit = s_u;
		if (s_u != null)
		{
			s_u.prev_sim_unit = sim_u;
		}
		sim_u.prev_sim_unit = null;
		slot = sim_u;
	}

	public void add_sim_unit_to_manager(IVP_Simulation_Unit sim_u)
	{
		ref IVP_Simulation_Unit slot = ref Unsafe.NullRef<IVP_Simulation_Unit>();
		if (sim_u.get_unit_movement_type() < IVP_MT_NOT_SIM)
		{
			slot = ref sim_units_slots[0];
		}
		else
		{
			slot = ref still_slot;
		}
		add_unit_to_slot(sim_u, ref slot);
	}

	public void rem_unit_from_slot(IVP_Simulation_Unit sim_u, ref IVP_Simulation_Unit slot)
	{
		IVP_Simulation_Unit prev_u, next_u;
		prev_u = sim_u.prev_sim_unit;
		next_u = sim_u.next_sim_unit;

		if (prev_u != null)
		{
			prev_u.next_sim_unit = next_u;
		}
		else
		{
			slot = next_u;
		}
		if (next_u != null)
		{
			next_u.prev_sim_unit = prev_u;
		}
	}

	public void rem_sim_unit_from_manager(IVP_Simulation_Unit sim_u)
	{
		ref IVP_Simulation_Unit slot = ref Unsafe.NullRef<IVP_Simulation_Unit>();
		if (sim_u.get_unit_movement_type() < IVP_MT_NOT_SIM)
		{
			slot = ref sim_units_slots[0];
		}
		else
		{
			slot = ref still_slot;
		}
		rem_unit_from_slot(sim_u, ref slot);
	}

	public void simulate_sim_units_psi(IVP_Environment env, IVP_U_Vector<IVP_Core> touched_cores)
	{
		IVP_Simulation_Unit s_u;
		IVP_Simulation_Unit n0_su;
		IVP_Simulation_Unit n1_su;
		IVP_Simulation_Unit n2_su;

		IVP_Sim_Units_Manager sman = this;
		IVP_Event_Sim es = new IVP_Event_Sim(env);

		s_u = sman.sim_units_slots[0];
		if (s_u == null) goto sim_units_0;
		n0_su = s_u.next_sim_unit;
		if (n0_su == null) goto sim_units_1;
		n1_su = n0_su.next_sim_unit;
		if (n1_su == null) goto sim_units_2;
		n2_su = n1_su.next_sim_unit;

		while (n2_su != null)
		{
			s_u.simulate_single_sim_unit_psi(es, touched_cores);

			s_u = n0_su;
			n0_su = n1_su;
			n1_su = n2_su;
			n2_su = n2_su.next_sim_unit;
		}
		n1_su.simulate_single_sim_unit_psi(es, touched_cores);
	sim_units_2:
		n0_su.simulate_single_sim_unit_psi(es, touched_cores);
	sim_units_1:
		s_u.simulate_single_sim_unit_psi(es, touched_cores);
	sim_units_0:

		;
	}
}

public partial class IVP_Standard_Gravity_Controller
{
	public void set_standard_gravity(ref IVP_U_Point gravity)
	{
		grav_vec.set(in gravity);
	}

	public virtual void do_simulation_controller(IVP_Event_Sim es, IVP_U_Vector<IVP_Core> core_list)
	{
		int i;
		for (i = core_list.len() - 1; i >= 0; i--)
		{
			IVP_Core my_core = core_list.element_at(i);

			if (my_core.pinned == IVP_FALSE)
			{
				my_core.global_damp_core(es.delta_time);
				my_core.commit_all_async_pushes();
				my_core.speed.add_multiple(in this.grav_vec, es.delta_time);
			}
		}
	}
}
