using System;
using System.Runtime.InteropServices;

namespace Liberty.Physics;

public partial class IVP_point_hash
{
	protected int point_to_index(IVP_Poly_Point point)
	{
		return hash_index(MemoryMarshal.AsBytes((ReadOnlySpan<IVP_DOUBLE>)point.base_point.k));
	}

	protected override IVP_BOOL compare(object elem0, object elem1)
	{
		if (MemoryMarshal.AsBytes((ReadOnlySpan<IVP_DOUBLE>)((IVP_Poly_Point)elem0).base_point.k)
			.SequenceEqual(MemoryMarshal.AsBytes((ReadOnlySpan<IVP_DOUBLE>)((IVP_Poly_Point)elem1).base_point.k)))
		{
			return IVP_TRUE;
		}
		return IVP_FALSE;
	}
}

public unsafe partial class IVP_I_Point_VHash
{
	protected int point_to_index(IVP_U_Point* point)
	{
		return hash_index(new ReadOnlySpan<byte>(&point->k, sizeof(IVP_DOUBLE) * 3));
	}

	protected override IVP_BOOL compare(object elem0, object elem1)
	{
		if (new ReadOnlySpan<byte>((void*)(nint)elem0, sizeof(IVP_DOUBLE) * 3)
			.SequenceEqual(new ReadOnlySpan<byte>((void*)(nint)elem1, sizeof(IVP_DOUBLE) * 3)))
		{
			return IVP_TRUE;
		}
		return IVP_FALSE;
	}
}
