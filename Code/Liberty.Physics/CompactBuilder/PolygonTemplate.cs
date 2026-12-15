using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class PolygonTemplate
{
	public int PointCount;
	public FloatPoint[] Points = [];

	public int LineCount;
	public LineTemplate[] Lines = [];

	public int SurfaceCount;
	public SurfaceTemplate[] Surfaces = [];

	public PolygonTemplate()
	{
		this.PointCount = this.SurfaceCount = this.LineCount = 0;
	}
}
