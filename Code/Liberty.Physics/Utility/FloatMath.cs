using System;

namespace Liberty.Physics.Utility;

internal static class FloatMath
{
	public const int ExponentOfOne = 0x7f;

	public static int GetExponent(float value) { return (int)((BitConverter.SingleToUInt32Bits(value) >> 23) & 0xff) - ExponentOfOne; }

	public static float InverseSqrt(float square)
	{
		return 1.0f / MathF.Sqrt(square);
	}

	public static float ApproximateCos(float angle)
	{
		float squaredAngle = angle * angle;
		return 1.0f - (1.0f / 2.0f) * squaredAngle + (1.0f / 24.0f) * squaredAngle * squaredAngle;
	}

	public static float AsinUpperBound(float angle)
	{
		float squaredAngle = angle * angle;
		float cubedAngle = angle * squaredAngle;
		float angleToTheFifth = cubedAngle * squaredAngle;
		return angle + (1.0f / 6.0f) * cubedAngle + 0.40414f * angleToTheFifth;
	}

	public static ResultCode Invert2x2Matrix(
		float a1, float b1,
		float a2, float b2,
		ref float inverseA1, ref float inverseB1,
		ref float inverseA2, ref float inverseB2)
	{
		float determinant;
		determinant = (a1 * b2) - (b1 * a2);
		if (determinant * determinant < NumericLimits.DoubleEpsilon * NumericLimits.DoubleEpsilon)
		{
			return ResultCode.Fault;
		}

		float inverseDeterminant = 1.0f / determinant;
		inverseA1 = b2 * inverseDeterminant;
		inverseB1 = -a2 * inverseDeterminant;
		inverseA2 = -b1 * inverseDeterminant;
		inverseB2 = a1 * inverseDeterminant;
		return ResultCode.Success;
	}
}
