using System;

namespace Liberty.Physics.Utility;

internal struct FloatTriple
{
	public FixedArray3<float> Coordinates;

	public void Set(ReadOnlySpan<float> coordinates)
	{
		Coordinates[0] = coordinates[0];
		Coordinates[1] = coordinates[1];
		Coordinates[2] = coordinates[2];
	}
}
