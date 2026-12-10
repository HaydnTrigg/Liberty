namespace Liberty.Physics;

public partial class IVP_Template_Polygon
{
	public IVP_Template_Polygon()
	{
		this.n_points = this.n_surfaces = this.n_lines = 0;
		this.points = null;
		this.surfaces = null;
		this.lines = null;
	}
}

public partial class IVP_Template_Surface
{
	public IVP_Template_Surface()
	{
	}

	public void close_surface()
	{
		this.lines = null;
		this.revert_line = null;
	}

	public int get_surface_index()
	{
		int i;
		for (i = 0; templ_poly.surfaces[i] != this; i++) { }
		return i;
	}
}
