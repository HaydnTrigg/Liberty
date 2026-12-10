global using static Liberty.Physics.ivp_ray_solver;
global using static Liberty.Physics.IVP_RAY_SOLVER_FLAGS;

using System;

namespace Liberty.Physics;

public static class ivp_ray_solver
{
	public const int IVP_MAX_NUM_RAY_HITS = 256;
}

public enum IVP_RAY_SOLVER_FLAGS
{
	IVP_RAY_SOLVER_ALL = 0,
	IVP_RAY_SOLVER_IGNORE_PHANTOMS = 1,
	IVP_RAY_SOLVER_IGNORE_MOVINGS = 2,
	IVP_RAY_SOLVER_IGNORE_STATICS = 4,
}

public unsafe partial class IVP_Ray_Hit
{
	public IVP_U_Float_Point hit_surface_direction_os;
	public IVP_Real_Object hit_real_object;
	public IVP_Compact_Ledge* hit_compact_ledge;
	public IVP_Compact_Triangle* hit_compact_triangle;
	public IVP_FLOAT hit_distance;
}

public partial class IVP_Ray_Solver_Template
{
	public IVP_U_Point ray_start_point;
	public IVP_U_Float_Point ray_normized_direction;
	public IVP_FLOAT ray_length;
	public IVP_RAY_SOLVER_FLAGS ray_flags;
}

public unsafe interface IVP_Ray_Hit_Listener
{
	void add_hit_object(IVP_Real_Object @object, IVP_Compact_Ledge* compact_ledge, IVP_Compact_Triangle* compact_triangle, IVP_DOUBLE hit_dist, ref IVP_U_Point hit_sur_vec_os);
}

public unsafe partial class IVP_Ray_Solver_Os
{
	protected IVP_U_Point ray_start_point;
	protected IVP_U_Float_Point ray_center_point;
	protected IVP_U_Point ray_end_point;
	protected IVP_U_Float_Point ray_direction;
	protected IVP_Ray_Hit_Listener hit_listener;
	protected IVP_Real_Object @object;
	protected IVP_FLOAT ray_length;

}

public abstract unsafe partial class IVP_Ray_Solver : IVP_Ray_Hit_Listener
{
	public IVP_U_Point ray_start_point;
	public IVP_U_Point ray_end_point;
	public IVP_U_Float_Point ray_center_point;
	public IVP_U_Float_Point ray_direction;
	public IVP_FLOAT ray_length;
	public IVP_RAY_SOLVER_FLAGS ray_flags;

	public abstract void add_hit_object(IVP_Real_Object @object, IVP_Compact_Ledge* compact_ledge, IVP_Compact_Triangle* compact_triangle, IVP_DOUBLE hit_dist, ref IVP_U_Point hit_sur_vec_os);

}

public unsafe partial class IVP_Ray_Solver_Min_Hash : IVP_Ray_Solver
{
	private readonly IVP_U_Min_Hash output_min_hash = new IVP_U_Min_Hash(8);
	private readonly IVP_Ray_Hit[] hit_info = new IVP_Ray_Hit[IVP_MAX_NUM_RAY_HITS];

	public IVP_U_Min_Hash get_result_min_hash() { return output_min_hash; }

	public IVP_Ray_Solver_Min_Hash(IVP_Ray_Solver_Template templ) : base(templ)
	{
		;
	}
}
