using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class IndexedPointHash : ValueHash
{
	public void AddPoint(in FloatPoint point)
	{
		AddWithHashIndex(point, PointToIndex(in point));
	}

	public FloatPoint? FindPoint(in FloatPoint point)
	{
		object? found = FindElement(point, (uint)PointToIndex(in point));
		return found != null ? (FloatPoint)found : null;
	}

	public IndexedPointHash(int initialSize) : base(initialSize) { }

	protected int PointToIndex(in FloatPoint point)
	{
		return HashIndex(point.Coordinates);
	}

	protected override bool AreEqual(object firstElement, object secondElement)
	{
		FloatPoint firstPoint = (FloatPoint)firstElement;
		FloatPoint secondPoint = (FloatPoint)secondElement;
		if (SameBits(in firstPoint.Coordinates, in secondPoint.Coordinates))
		{
			return true;
		}
		return false;
	}
}
