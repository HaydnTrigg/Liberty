namespace Liberty.Physics;

public partial class IVP_point_hash
{
	protected int point_to_index(IVP_Poly_Point point)
	{
		return hash_index(point.base_point.k);
	}

	protected override bool compare(object elem0, object elem1)
	{
		if (same_bits(in ((IVP_Poly_Point)elem0).base_point.k, in ((IVP_Poly_Point)elem1).base_point.k))
		{
			return true;
		}
		return false;
	}
}

public partial class IVP_I_Point_VHash
{
	protected int point_to_index(in IVP_U_Point point)
	{
		return hash_index(point.k);
	}

	protected override bool compare(object elem0, object elem1)
	{
		IVP_U_Point point0 = (IVP_U_Point)elem0;
		IVP_U_Point point1 = (IVP_U_Point)elem1;
		if (same_bits(in point0.k, in point1.k))
		{
			return true;
		}
		return false;
	}
}
