namespace Liberty.Physics;

public unsafe ref partial struct IVP_Compact_Ledge_Mass_Center_Solver
{
	private ref readonly IVP_U_Matrix transform;

	public IVP_DOUBLE msum;
	public IVP_DOUBLE mzsum;
	public IVP_DOUBLE mzzsum;
}

public unsafe partial struct IVP_Compact_Ledge_Find_Mass_Center
{
	public IVP_U_Float_Point sum_mass;
	public IVP_DOUBLE qsum_surface;
	public IVP_DOUBLE sum_det;

	public IVP_U_Point get_mass_center()
	{
		IVP_U_Point res = default; res.set_multiple(in sum_mass, 1.0f / sum_det);
		return res;
	}
}

public static unsafe partial class IVP_Rot_Inertia_Solver
{
}
