using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class PointSoupPlane
{
	public FloatPoint Normal;
	public VectorList<FloatPoint> Points = new VectorList<FloatPoint>();

	public float GetAreaSize()
	{
		float sum = (float)(0.0);
		FloatPoint firstPoint = Points.ElementAt(0);
		for (int pointIndex = 0; pointIndex < Points.Count(); pointIndex++)
		{
			int nextIndex = (pointIndex + 1) % Points.Count();
			FloatPoint point = Points.ElementAt(pointIndex);
			FloatPoint nextPoint = Points.ElementAt(nextIndex);
			FloatPoint edgeDirection = default; edgeDirection.Subtract(in nextPoint, in point);
			FloatPoint offsetFromFirst = default; offsetFromFirst.Subtract(in point, in firstPoint);
			FloatPoint crossProduct = default; crossProduct.CalculateCrossProduct(in edgeDirection, in offsetFromFirst);
			sum += crossProduct.DotProduct(in this.Normal);
		}
		return sum;
	}

	public float GetSquaredLengthOfAllEdges()
	{
		float sum = (float)(0.0);
		for (int pointIndex = 0; pointIndex < Points.Count(); pointIndex++)
		{
			int nextIndex = (pointIndex + 1) % Points.Count();
			FloatPoint point = Points.ElementAt(pointIndex);
			FloatPoint nextPoint = Points.ElementAt(nextIndex);
			sum += point.SquaredDistanceTo(in nextPoint);
		}
		return sum;
	}
}
