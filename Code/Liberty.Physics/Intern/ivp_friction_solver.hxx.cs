global using static Liberty.Physics.ivp_friction_solver;

namespace Liberty.Physics;

public static partial class ivp_friction_solver
{
	public const float IVP_DESCENDING_SPEEDUP = 20.0f;
}

public class IVP_Vector_of_Contact_Info_512 : IVP_U_Vector<IVP_Impact_Solver_Long_Term>
{
	public IVP_Vector_of_Contact_Info_512() : base(512, true) { }
}

public partial class IVP_Friction_Solver
{
	public IVP_Great_Matrix_Many_Zero dist_change_mat = new IVP_Great_Matrix_Many_Zero();
	public IVP_DOUBLE correct_x_factor;
	public IVP_Environment l_environment;
	public IVP_Event_Sim es;

	public IVP_Vector_of_Contact_Info_512 contact_info_vector = new IVP_Vector_of_Contact_Info_512();

	public int gauss_succed;

	public static IVP_DOUBLE get_closing_speed_core_i(IVP_Impact_Solver_Long_Term info,
		int core_index_i,
		in IVP_U_Float_Point rot_sped_cs, ref IVP_U_Float_Point speed_ws)
	{
		IVP_DOUBLE result = speed_ws.dot_product(in info.surf_normal) +
			rot_sped_cs.dot_product(in info.contact_cross_nomal_cs[core_index_i]);
		return result;
	}

	public static IVP_DOUBLE get_inv_virtual_mass(IVP_Impact_Solver_Long_Term i) { return i.inv_virtual_mass; }

	public static void apply_impulse(IVP_Impact_Solver_Long_Term info, IVP_DOUBLE impulse)
	{
		IVP_Core c0;
		if ((c0 = info.contact_core[0]) != null)
		{
			IVP_U_Float_Point hp = default; hp.set_pairwise_mult(in info.contact_cross_nomal_cs[0], c0.get_inv_rot_inertia());
			c0.rot_speed.add_multiple(in hp, -impulse);
			c0.speed.add_multiple(in info.surf_normal, -impulse * c0.get_inv_mass());
		}

		IVP_Core c1;
		if ((c1 = info.contact_core[1]) != null)
		{
			IVP_U_Float_Point hp = default; hp.set_pairwise_mult(in info.contact_cross_nomal_cs[1], c1.get_inv_rot_inertia());
			c1.rot_speed.add_multiple(in hp, impulse);
			c1.speed.add_multiple(in info.surf_normal, impulse * c1.get_inv_mass());
		}
	}

	public static void async_apply_impulse(IVP_Impact_Solver_Long_Term info, IVP_DOUBLE impulse)
	{
		IVP_Core c0;
		if ((c0 = info.contact_core[0]) != null)
		{
			IVP_U_Float_Point hp = default; hp.set_pairwise_mult(in info.contact_cross_nomal_cs[0], c0.get_inv_rot_inertia());
			c0.rot_speed_change.add_multiple(in hp, -impulse);
			c0.speed_change.add_multiple(in info.surf_normal, -impulse * c0.get_inv_mass());
		}

		IVP_Core c1;
		if ((c1 = info.contact_core[1]) != null)
		{
			IVP_U_Float_Point hp = default; hp.set_pairwise_mult(in info.contact_cross_nomal_cs[1], c1.get_inv_rot_inertia());
			c1.rot_speed_change.add_multiple(in hp, impulse);
			c1.speed_change.add_multiple(in info.surf_normal, impulse * c1.get_inv_mass());
		}
	}

	public static void test_push_core_i(IVP_Impact_Solver_Long_Term info, int core_index,
		ref IVP_U_Float_Point rot_change, ref IVP_U_Float_Point speed_change, IVP_FLOAT factor)
	{
		IVP_Core c0 = info.contact_core[core_index];
		rot_change.set_pairwise_mult(in info.contact_cross_nomal_cs[core_index], c0.get_inv_rot_inertia());
		if (factor < 0.0f)
		{
			rot_change.set_negative(in rot_change);
		}
		speed_change.set_multiple(in info.surf_normal, c0.get_inv_mass() * factor);
	}

	public static IVP_DOUBLE calc_desired_gap_speed(IVP_DOUBLE closing_speed, IVP_DOUBLE gap_diff, IVP_FLOAT speedup_factor)
	{
		IVP_DOUBLE use_delay = speedup_factor;
		if (gap_diff < 0.0f)
		{
			use_delay *= IVP_DESCENDING_SPEEDUP;
		}
		return gap_diff * use_delay + closing_speed;
	}
}
