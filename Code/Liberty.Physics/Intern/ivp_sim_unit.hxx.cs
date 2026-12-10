global using static Liberty.Physics.ivp_sim_unit;

namespace Liberty.Physics;

public static partial class ivp_sim_unit
{
	public const int IVP_SIM_SLOTS_NUM = 100;
}

public partial class IVP_Sim_Unit_Controller_Core_List
{
	public IVP_Controller l_controller;
	public IVP_Vector_of_Cores_2 cores_controlled_by = new IVP_Vector_of_Cores_2();
}

public partial class IVP_Simulation_Unit
{
	private IVP_Movement_Type sim_unit_movement_type;

	public IVP_BOOL union_find_needed_for_sim_unit;
	public IVP_BOOL sim_unit_has_fast_objects;
	public IVP_BOOL sim_unit_just_slowed_down;

	public IVP_Simulation_Unit prev_sim_unit;
	public IVP_Simulation_Unit next_sim_unit;

	public IVP_Vector_of_Cores_2 sim_unit_cores = new IVP_Vector_of_Cores_2();
	public IVP_U_Vector<IVP_Sim_Unit_Controller_Core_List> controller_cores = new IVP_U_Vector<IVP_Sim_Unit_Controller_Core_List>();

	public void sim_unit_ensure_in_simulation()
	{
		if (sim_unit_movement_type >= IVP_MT_NOT_SIM)
		{
			this.sim_unit_revive_for_simulation(sim_unit_cores.element_at(0).environment);
		}
		else
		{
			sim_unit_ensure_cores_movement();
		}
	}

	public IVP_Movement_Type get_unit_movement_type() { return (IVP_Movement_Type)sim_unit_movement_type; }
	public void set_unit_movement_type(IVP_Movement_Type mm_type) { sim_unit_movement_type = mm_type; }
}

public partial class IVP_Sim_Units_Manager
{
	public IVP_Environment l_environment;
	public IVP_Time nb;
	public IVP_Time bt;

	public IVP_Simulation_Unit[] sim_units_slots = new IVP_Simulation_Unit[IVP_SIM_SLOTS_NUM];
	public IVP_Simulation_Unit still_slot;
}
