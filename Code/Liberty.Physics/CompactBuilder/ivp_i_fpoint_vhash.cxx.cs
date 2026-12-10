using System;

namespace Liberty.Physics;

public unsafe partial class IVP_I_FPoint_VHash
{
	protected int point_to_index(IVP_U_Float_Point* point)
	{
		return hash_index(new ReadOnlySpan<byte>(&point->k, sizeof(IVP_FLOAT) * 3));
	}

	protected override IVP_BOOL compare(object elem0, object elem1)
	{
		if (new ReadOnlySpan<byte>((void*)(nint)elem0, sizeof(IVP_FLOAT) * 3)
			.SequenceEqual(new ReadOnlySpan<byte>((void*)(nint)elem1, sizeof(IVP_FLOAT) * 3)))
		{
			return IVP_TRUE;
		}
		return IVP_FALSE;
	}
}
