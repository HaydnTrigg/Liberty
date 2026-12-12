namespace Liberty.Physics.Utility;

internal static class NumericLimits
{
	public const float FloatEpsilon = 1e-10f;
	public const float FloatResolution = 1e-6f;
	public const float FloatMax = 1e20f;

	public const float Pi = 3.14159265358979323846f;
	public const float DoubleMax = FloatMax;
	public const float DoubleResolution = FloatResolution;
	public const float DoubleEpsilon = FloatEpsilon;
	public const float MaxWorldCoordinate = 3000.0f;

	public const float MaxObjectSize = 1000.0f;
	public const float MinEdgeLength = 0.01f;
	public const float WorldResolution = MaxWorldCoordinate * DoubleResolution;
}
