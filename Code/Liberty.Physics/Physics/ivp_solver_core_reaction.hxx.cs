global using IVP_U_Point_4 = Liberty.Physics.IVP_U_Float_Point;

namespace Liberty.Physics;

public partial struct IVP_U_Float_Point
{
	public readonly IVP_DOUBLE dot_product4(in IVP_U_Point_4 o)
	{
		return k[0] * o.k[0] + k[1] * o.k[1] + k[2] * o.k[2] + hesse_val * o.hesse_val;
	}

	public void set_line_wise_mult4(in IVP_U_Point_4 a, in IVP_U_Point_4 b)
	{
		IVP_DOUBLE x = a.k[0] * b.k[0];
		IVP_DOUBLE y = a.k[1] * b.k[1];
		IVP_DOUBLE z = a.k[2] * b.k[2];
		IVP_DOUBLE w = a.hesse_val * b.hesse_val;
		this.k[0] = x;
		this.k[1] = y;
		this.k[2] = z;
		this.hesse_val = w;
	}
}

public unsafe partial class IVP_Solver_Core_Reaction
{
	public IVP_U_Float_Point*[] direction_ws = new IVP_U_Float_Point*[3];
	public IVP_Array3<IVP_U_Point_4> cross_direction_position_cs0;
	public IVP_Array3<IVP_U_Point_4> cross_direction_position_cs1;
	public IVP_Array2<IVP_Core> m_world_f_core_last_psi;
	public IVP_Array3<IVP_U_Point_4> cr_mult_inv0;
	public IVP_Array3<IVP_U_Point_4> cr_mult_inv1;

	public IVP_U_Matrix3 m_velocity_ds_f_impulse_ds;
	public IVP_U_Float_Point delta_velocity_ds;

	public ref IVP_U_Matrix3 get_m_velocity_ds_f_impulse_ds() { return ref m_velocity_ds_f_impulse_ds; }
}
