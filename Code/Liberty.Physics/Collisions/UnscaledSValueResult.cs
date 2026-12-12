using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal struct UnscaledSValueResult
{
	public FixedArray2<float> Checks;

	public readonly bool IsOutside()
	{
		uint firstCheckBits = BitConverter.SingleToUInt32Bits(Checks[0]);
		uint secondCheckBits = BitConverter.SingleToUInt32Bits(Checks[1]);
		uint signBit = firstCheckBits | secondCheckBits;
		return (signBit >> 31) != 0;
	}
}
