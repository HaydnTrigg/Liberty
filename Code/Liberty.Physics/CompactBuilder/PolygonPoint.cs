using System.Threading;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class PolygonPoint
{
	private static int s_serialCounter;

	public FloatPoint BasePoint;
	internal readonly int _serialNumber = Interlocked.Increment(ref s_serialCounter);

	public int CompactIndex;
}
