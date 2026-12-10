namespace Liberty.Physics;

public unsafe partial class IVP_I_FPoint_VHash : IVP_VHash
{
	public void add_point(IVP_U_Float_Point* point)
	{
		add_elem((nint)point, point_to_index(point));
	}

	public IVP_U_Float_Point* find_point(IVP_U_Float_Point* point)
	{
		object found = find_elem((nint)point, (uint)point_to_index(point));
		return found != null ? (IVP_U_Float_Point*)(nint)found : null;
	}

	public IVP_I_FPoint_VHash(int init_size) : base(init_size) { }
}
