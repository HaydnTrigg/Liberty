global using IVP_Template_Point = Liberty.Physics.IVP_U_Float_Point;

namespace Liberty.Physics;

public struct IVP_Template_Line
{
	public IVP_Array2<ushort> p;
}

public partial class IVP_Template_Polygon
{
	public int n_points;
	public IVP_Template_Point[] points;

	public int n_lines;
	public IVP_Template_Line[] lines;

	public int n_surfaces;
	public IVP_Template_Surface[] surfaces;
}

public struct IVP_Template_Triangle
{
	public IVP_Array3<IVP_Template_Point> tri_points;
}

public class IVP_Template_Ledge_Polygon_Soup
{
	public IVP_Template_Triangle[] templ_triangles_array;
}

public partial class IVP_Template_Surface
{
	public IVP_U_Point normal;

	public int n_lines;
	public ushort[] lines;
	public sbyte[] revert_line;
}
