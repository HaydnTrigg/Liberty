using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal struct UnscaledEdgeEdgeResult
{
	public FixedArray2<float> FirstEdgeChecks;
	public FixedArray2<float> SecondEdgeChecks;

	public readonly bool IsOutsideFirstEdge()
	{
		uint firstCheckBits = BitConverter.SingleToUInt32Bits(FirstEdgeChecks[0]);
		uint secondCheckBits = BitConverter.SingleToUInt32Bits(FirstEdgeChecks[1]);
		uint signBit = firstCheckBits | secondCheckBits;
		return (signBit >> 31) != 0;
	}

	public readonly bool IsOutsideSecondEdge()
	{
		uint firstCheckBits = BitConverter.SingleToUInt32Bits(SecondEdgeChecks[0]);
		uint secondCheckBits = BitConverter.SingleToUInt32Bits(SecondEdgeChecks[1]);
		uint signBit = firstCheckBits | secondCheckBits;
		return (signBit >> 31) != 0;
	}
}
