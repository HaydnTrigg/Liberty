
using System;
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public unsafe partial class IVP_Solver_Core_Reaction
{
	private void init_trans_ws(in IVP_U_Point pos_ws, IVP_Core core,
		Span<IVP_U_Point_4> cross_direction_position_cs,
		Span<IVP_U_Point_4> cr_mult_inv, IVP_FLOAT sign)
	{
		ref readonly IVP_U_Matrix m_world_f_core = ref core.get_m_world_f_core_PSI();
		m_world_f_core_last_psi[0] = core;

		IVP_U_Float_Point pos_rel_core = default;
		pos_rel_core.subtract(in pos_ws, in core.get_position_PSI());

		ref readonly IVP_U_Point_4 im = ref core.get_inv_masses();

		{
			IVP_U_Float_Point cross_ws = default;
			cross_ws.inline_calc_cross_product(in pos_rel_core, in *direction_ws[0]);

			m_world_f_core.inline_vimult3(in cross_ws, ref cross_direction_position_cs[0]);
			cross_direction_position_cs[0].hesse_val = 1.0f;

			cr_mult_inv[0].set_line_wise_mult4(in cross_direction_position_cs[0], in im);

			IVP_DOUBLE val = m_velocity_ds_f_impulse_ds.get_elem(0, 0) + cr_mult_inv[0].dot_product4(in cross_direction_position_cs[0]);
			m_velocity_ds_f_impulse_ds.set_elem(0, 0, val);

			IVP_DOUBLE a = core.rot_speed.dot_product(in cross_direction_position_cs[0]) + core.speed.dot_product(in *direction_ws[0]);
			delta_velocity_ds.k[0] += a * sign;
		}

		if (direction_ws[1] != null)
		{
			IVP_U_Float_Point cross_ws = default;
			cross_ws.inline_calc_cross_product(in pos_rel_core, in *direction_ws[1]);

			m_world_f_core.inline_vimult3(in cross_ws, ref cross_direction_position_cs[1]);
			cross_direction_position_cs[1].hesse_val = 1.0f;

			cr_mult_inv[1].set_line_wise_mult4(in cross_direction_position_cs[1], in im);

			IVP_DOUBLE val = m_velocity_ds_f_impulse_ds.get_elem(1, 1) + cr_mult_inv[1].dot_product4(in cross_direction_position_cs[1]);
			m_velocity_ds_f_impulse_ds.set_elem(1, 1, val);

			val = m_velocity_ds_f_impulse_ds.get_elem(0, 1) + cr_mult_inv[1].dot_product(in cross_direction_position_cs[0]);
			m_velocity_ds_f_impulse_ds.set_elem(0, 1, val);

			IVP_DOUBLE a = core.rot_speed.dot_product(in cross_direction_position_cs[1]) + core.speed.dot_product(in *direction_ws[1]);
			delta_velocity_ds.k[1] += a * sign;
		}
		else
		{
			return;
		}

		if (direction_ws[2] != null)
		{
			IVP_U_Float_Point cross_ws = default;
			cross_ws.inline_calc_cross_product(in pos_rel_core, in *direction_ws[2]);

			m_world_f_core.inline_vimult3(in cross_ws, ref cross_direction_position_cs[2]);
			cross_direction_position_cs[2].hesse_val = 1.0f;

			cr_mult_inv[2].set_line_wise_mult4(in cross_direction_position_cs[2], in im);

			IVP_DOUBLE val = m_velocity_ds_f_impulse_ds.get_elem(2, 2) + cr_mult_inv[2].dot_product4(in cross_direction_position_cs[2]);
			m_velocity_ds_f_impulse_ds.set_elem(2, 2, val);

			val = m_velocity_ds_f_impulse_ds.get_elem(0, 2) + cr_mult_inv[2].dot_product(in cross_direction_position_cs[0]);
			m_velocity_ds_f_impulse_ds.set_elem(0, 2, val);

			val = m_velocity_ds_f_impulse_ds.get_elem(1, 2) + cr_mult_inv[2].dot_product(in cross_direction_position_cs[1]);
			m_velocity_ds_f_impulse_ds.set_elem(1, 2, val);

			IVP_DOUBLE a = core.rot_speed.dot_product(in cross_direction_position_cs[2]) + core.speed.dot_product(in *direction_ws[2]);
			delta_velocity_ds.k[2] += a * sign;
		}
	}

	public void init_reaction_solver_translation_ws(IVP_Core core_0, IVP_Core core_1, ref IVP_U_Point pos_ws,
		ref IVP_U_Float_Point direction_0_ws,
		ref IVP_U_Float_Point direction_1_ws,
		ref IVP_U_Float_Point direction_2_ws)
	{
		direction_ws[0] = (IVP_U_Float_Point*)Unsafe.AsPointer(ref direction_0_ws);
		direction_ws[1] = (IVP_U_Float_Point*)Unsafe.AsPointer(ref direction_1_ws);
		direction_ws[2] = (IVP_U_Float_Point*)Unsafe.AsPointer(ref direction_2_ws);

		if (!Unsafe.IsNullRef(ref direction_1_ws))
		{
			m_velocity_ds_f_impulse_ds = default;
			delta_velocity_ds.set_to_zero();
		}
		else
		{
			m_velocity_ds_f_impulse_ds.set_elem(0, 0, 0.0f);
			delta_velocity_ds.k[0] = 0;
		}

		if (core_0 != null)
		{
			init_trans_ws(in pos_ws, core_0, cross_direction_position_cs0, cr_mult_inv0, 1.0f);
		}

		if (core_1 != null)
		{
			init_trans_ws(in pos_ws, core_1, cross_direction_position_cs1, cr_mult_inv1, -1.0f);
		}
	}

	public void exert_impulse_dim2(IVP_Core core_0, IVP_Core core_1, ref IVP_U_Float_Point impulse_ds)
	{
		if (core_0 != null)
		{
			IVP_DOUBLE inv_m = core_0.get_inv_mass();
			core_0.speed.add_multiple(in *direction_ws[0], impulse_ds.k[0] * inv_m);
			core_0.speed.add_multiple(in *direction_ws[1], impulse_ds.k[1] * inv_m);
			core_0.rot_speed.add_multiple(in cr_mult_inv0[0], impulse_ds.k[0]);
			core_0.rot_speed.add_multiple(in cr_mult_inv0[1], impulse_ds.k[1]);
		}

		if (core_1 != null)
		{
			IVP_DOUBLE inv_m = core_1.get_inv_mass();
			core_1.speed.add_multiple(in *direction_ws[0], -impulse_ds.k[0] * inv_m);
			core_1.speed.add_multiple(in *direction_ws[1], -impulse_ds.k[1] * inv_m);
			core_1.rot_speed.add_multiple(in cr_mult_inv1[0], -impulse_ds.k[0]);
			core_1.rot_speed.add_multiple(in cr_mult_inv1[1], -impulse_ds.k[1]);
		}
	}
}
