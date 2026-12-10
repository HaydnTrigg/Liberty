global using static Liberty.Physics.IVP_SURMAN_TYPE;

namespace Liberty.Physics;

public enum IVP_SURMAN_TYPE
{
	IVP_SURMAN_POLYGON,
	IVP_SURMAN_BALL,
}

public partial class IVP_Vector_of_Ledges_16 : IVP_U_BigVector_Ptr<IVP_Compact_Ledge>
{
	public IVP_Vector_of_Ledges_16() : base(16, true) { }
}

public partial class IVP_Vector_of_Ledges_256 : IVP_U_BigVector_Ptr<IVP_Compact_Ledge>
{
	public IVP_Vector_of_Ledges_256() : base(256, true) { }
}

public abstract unsafe partial class IVP_SurfaceManager
{
	public abstract IVP_Compact_Ledge* get_single_convex();

	public abstract void get_mass_center(ref IVP_U_Float_Point mass_center_out);
	public abstract void get_radius_and_radius_dev_to_given_center(in IVP_U_Float_Point center, ref IVP_FLOAT radius, ref IVP_FLOAT radius_deviation);
	public abstract void get_rotation_inertia(ref IVP_U_Float_Point rotation_inertia_out);

	public abstract void get_all_ledges_within_radius(in IVP_U_Point observer_position_object, IVP_DOUBLE radius,
		IVP_Compact_Ledge* root_ledge, IVP_Real_Object other_object, IVP_Compact_Ledge* other_reference_ledge,
		IVP_U_BigVector_Ptr<IVP_Compact_Ledge> resulting_ledges);
	public abstract void get_all_terminal_ledges(IVP_U_BigVector_Ptr<IVP_Compact_Ledge> resulting_ledges);

	public abstract void insert_all_ledges_hitting_ray(IVP_Ray_Solver ray_solver, IVP_Real_Object @object);

	public virtual void add_reference_to_ledge(IVP_Compact_Ledge* ledge) { }
	public virtual void remove_reference_to_ledge(IVP_Compact_Ledge* ledge) { }

	public abstract IVP_SURMAN_TYPE get_type();
}
