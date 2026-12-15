using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class PointHash : ValueHash
{
	public void AddPoint(PolygonPoint point)
	{
		AddWithHashIndex(point, PointToIndex(point));
	}

	public PolygonPoint? FindPoint(PolygonPoint point)
	{
		return (PolygonPoint?)FindElement(point, (uint)PointToIndex(point));
	}

	public PointHash(int initialSize) : base(initialSize) { }

	protected int PointToIndex(PolygonPoint point)
	{
		return HashIndex(point.BasePoint.Coordinates);
	}

	protected override bool AreEqual(object firstElement, object secondElement)
	{
		if (SameBits(in ((PolygonPoint)firstElement).BasePoint.Coordinates, in ((PolygonPoint)secondElement).BasePoint.Coordinates))
		{
			return true;
		}
		return false;
	}
}
