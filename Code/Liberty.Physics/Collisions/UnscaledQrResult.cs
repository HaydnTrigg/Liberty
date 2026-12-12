using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal struct UnscaledQrResult
{
	public FixedArray3<float> Checks;

	public readonly bool IsOutside()
	{
		uint firstCheckBits = BitConverter.SingleToUInt32Bits(Checks[0]);
		uint secondCheckBits = BitConverter.SingleToUInt32Bits(Checks[1]);
		uint thirdCheckBits = BitConverter.SingleToUInt32Bits(Checks[2]);
		uint signBit = firstCheckBits | secondCheckBits | thirdCheckBits;
		return (signBit >> 31) != 0;
	}
}
