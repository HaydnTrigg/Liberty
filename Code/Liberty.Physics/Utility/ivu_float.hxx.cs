global using static Liberty.Physics.ivu_float;

using System;

namespace Liberty.Physics;

public static class ivu_float
{
	public const int IVP_EXP_FOR_ONE = 0x7f;

	public static int PFM_LD(float a) { return (int)((BitConverter.SingleToUInt32Bits(a) >> 23) & 0xff) - IVP_EXP_FOR_ONE; }
}

public static class IVP_Fast_Math
{
	public static IVP_DOUBLE isqrt(IVP_DOUBLE square, int resolution_steps)
	{
		return 1.0f / IVP_Inline_Math.ivp_sqrtf(square);
	}

	public static IVP_DOUBLE sqrt(IVP_DOUBLE x)
	{
		return IVP_Inline_Math.ivp_sqrtf(x);
	}
}
