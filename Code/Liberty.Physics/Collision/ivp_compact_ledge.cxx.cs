namespace Liberty.Physics;

public unsafe partial struct IVP_Compact_Edge
{
	public IVP_Compact_Edge()
	{
		set_start_point_index(0);
		set_opposite_index(0);
	}
}

public unsafe partial struct IVP_Compact_Triangle
{
	public IVP_Compact_Triangle()
	{
		this = default;
	}
}

public unsafe partial struct IVP_Compact_Ledge
{
	public void c_ledge_init()
	{
		this = default;
	}
}
