using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class SurfaceTemplate
{
	public FloatPoint Normal;

	public int LineCount;
	public ushort[] LineIndices = [];
	public sbyte[] LineReversed = [];

	public SurfaceTemplate()
	{
	}
}
