namespace Liberty.Physics;

public partial class IVP_point_hash : IVP_VHash
{
	public void add_point(IVP_Poly_Point point)
	{
		add_elem(point, point_to_index(point));
	}

	public IVP_Poly_Point find_point(IVP_Poly_Point point)
	{
		return (IVP_Poly_Point)find_elem(point, (uint)point_to_index(point));
	}

	public IVP_point_hash(int init_size) : base(init_size) { }
}

public unsafe partial class IVP_I_Point_VHash : IVP_VHash
{
	public void add_point(IVP_U_Point* point)
	{
		add_elem((nint)point, point_to_index(point));
	}

	public IVP_U_Point* find_point(IVP_U_Point* point)
	{
		object found = find_elem((nint)point, (uint)point_to_index(point));
		return found != null ? (IVP_U_Point*)(nint)found : null;
	}

	public IVP_I_Point_VHash(int init_size) : base(init_size) { }
}
