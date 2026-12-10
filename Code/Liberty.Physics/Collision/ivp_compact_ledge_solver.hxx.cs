using System;

namespace Liberty.Physics;

public struct IVP_Unscaled_QR_Result
{
	public IVP_Array3<IVP_FLOAT> checks;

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

}
