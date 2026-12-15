using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class LedgeSphere
{
	public FloatPoint Center;
	public float Radius;
	public FixedArray3<byte> BoxSizes;

	public CompactLedge? Ledge;
	public LedgeSphere? LeftChild, RightChild;

	public LedgeSphere()
	{
	}
}
