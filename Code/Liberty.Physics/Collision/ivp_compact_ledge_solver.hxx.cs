global using static Liberty.Physics.ivp_compact_ledge_solver;

using System;

namespace Liberty.Physics;

public static class ivp_compact_ledge_solver
{
	public const float IVP_MAGIC_INERTIA_RADIUS = 100.0f;
}

public struct IVP_Unscaled_QR_Result
{
	public IVP_Array3<IVP_FLOAT> checks;
	public IVP_FLOAT scale;

	public readonly IVP_BOOL is_outside()
	{
		uint a = BitConverter.SingleToUInt32Bits(checks[0]);
		uint b = BitConverter.SingleToUInt32Bits(checks[1]);
		uint c = BitConverter.SingleToUInt32Bits(checks[2]);
		uint sign_bit = a | b | c;
		return (IVP_BOOL)(sign_bit >> 31);
	}
}

public struct IVP_Unscaled_S_Result
{
	public IVP_Array2<IVP_FLOAT> checks;

	public readonly IVP_BOOL is_outside()
	{
		uint a = BitConverter.SingleToUInt32Bits(checks[0]);
		uint b = BitConverter.SingleToUInt32Bits(checks[1]);
		uint sign_bit = a | b;
		return (IVP_BOOL)(sign_bit >> 31);
	}
}

public struct IVP_Unscaled_KK_Result
{
	public IVP_Array2<IVP_FLOAT> checks_K;
	public IVP_Array2<IVP_FLOAT> checks_L;

	public readonly IVP_BOOL is_outside_K()
	{
		uint a = BitConverter.SingleToUInt32Bits(checks_K[0]);
		uint b = BitConverter.SingleToUInt32Bits(checks_K[1]);
		uint sign_bit = a | b;
		return (IVP_BOOL)(sign_bit >> 31);
	}

	public readonly IVP_BOOL is_outside_L()
	{
		uint a = BitConverter.SingleToUInt32Bits(checks_L[0]);
		uint b = BitConverter.SingleToUInt32Bits(checks_L[1]);
		uint sign_bit = a | b;
		return (IVP_BOOL)(sign_bit >> 31);
	}
}

public unsafe partial class IVP_KK_Input
{
	public IVP_U_Float_Point*[] L_Los = new IVP_U_Float_Point*[2];
	public IVP_Array2<IVP_U_Point> K_Los;
	public IVP_U_Point Kvec_Los;
	public IVP_U_Point Lvec_Los;
	public IVP_Compact_Edge* K;
	public IVP_Compact_Edge* L;
	public IVP_Cache_Ledge_Point cache_K;
	public IVP_Cache_Ledge_Point cache_L;
	public IVP_U_Point cross_KL_Los;

}

public static unsafe partial class IVP_Compact_Ledge_Solver
{
	public static IVP_DOUBLE calc_dot_product_vec_dot_connection(in IVP_U_Point vector, in IVP_U_Float_Point s0, in IVP_U_Float_Point e0)
	{
		IVP_DOUBLE ax = e0.k[0] - s0.k[0];
		IVP_DOUBLE ay = e0.k[1] - s0.k[1];
		IVP_DOUBLE az = e0.k[2] - s0.k[2];

		IVP_DOUBLE bx = ax * vector.k[0];
		IVP_DOUBLE by = ay * vector.k[1];
		IVP_DOUBLE bz = az * vector.k[2];

		return bx + by + bz;
	}

	public static IVP_Compact_Poly_Point* give_object_coords(IVP_Compact_Edge* edge, IVP_Compact_Ledge* ledge)
	{
		int point_index = edge->get_start_point_index();
		IVP_Compact_Poly_Point* res = &ledge->get_point_array()[point_index];
		return res;
	}

	public static IVP_Compact_Poly_Point* give_object_coords(IVP_Compact_Edge* edge, IVP_Cache_Ledge_Point clp)
	{
		int point_index = edge->get_start_point_index();
		IVP_Compact_Poly_Point* res = &clp.compact_poly_points[point_index];
		return res;
	}

	public static void calc_radius_to_given_center(IVP_Compact_Surface* c_surface_in, in IVP_U_Point center_in, ref IVP_DOUBLE radius_out)
	{
		calc_radius_to_given_center(c_surface_in, in center_in, ref radius_out, ref System.Runtime.CompilerServices.Unsafe.NullRef<IVP_DOUBLE>());
	}

	public static void calc_radius_to_given_center(IVP_Compact_Ledge* c_ledge, in IVP_U_Point center_in, ref IVP_DOUBLE radius_out)
	{
		calc_radius_to_given_center(c_ledge, in center_in, ref radius_out, ref System.Runtime.CompilerServices.Unsafe.NullRef<IVP_DOUBLE>());
	}

}
