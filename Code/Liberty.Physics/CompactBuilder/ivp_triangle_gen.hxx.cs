namespace Liberty.Physics;

public partial class P_Sur_2D_Point
{
	public IVP_U_Point base_point;
	public int point_num;

	public int was_reached;
	public P_Sur_2D_Line line_ref;
}

public partial class P_Sur_2D_Line : P_List_Elem<P_Sur_2D_Line>
{
	public P_Sur_2D_Line next;
	public P_Sur_2D_Line prev;

	public P_Sur_2D_Point start_point;
	public P_Sur_2D_Point end_point;

	public IVP_DOUBLE delta_x;
	public IVP_DOUBLE delta_y;

	P_Sur_2D_Line P_List_Elem<P_Sur_2D_Line>.next { get => next; set => next = value; }
	P_Sur_2D_Line P_List_Elem<P_Sur_2D_Line>.prev { get => prev; set => prev = value; }
}

public partial class P_Sur_2D_Triangle : P_List_Elem<P_Sur_2D_Triangle>
{
	public P_Sur_2D_Triangle next;
	public P_Sur_2D_Triangle prev;

	public IVP_Array3<int> point_nums;

	P_Sur_2D_Triangle P_List_Elem<P_Sur_2D_Triangle>.next { get => next; set => next = value; }
	P_Sur_2D_Triangle P_List_Elem<P_Sur_2D_Triangle>.prev { get => prev; set => prev = value; }
}

public partial class P_Sur_2D
{
	public IVP_Object_Polygon_Tetra orig_tetras;
	public IVP_Template_Surface orig_surface;

	public P_List<P_Sur_2D_Line> lines = new P_List<P_Sur_2D_Line>();
	public P_List<P_Sur_2D_Triangle> triangles = new P_List<P_Sur_2D_Triangle>();
	public P_Sur_2D_Line[] line_array;
	public P_Sur_2D_Point[] point_array;
}
