using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class Surface2DPoint
{
	public FloatPoint BasePoint;
	public int PointNumber;

	public Surface2DPoint(int pointNumber)
	{
		PointNumber = pointNumber;
	}
}
