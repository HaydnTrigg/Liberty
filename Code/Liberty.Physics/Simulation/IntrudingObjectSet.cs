using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal sealed class IntrudingObjectSet
{
	public readonly ActiveSet<RealObject> Objects = new ActiveSet<RealObject>(16);
	public readonly ValueHashStore<int> MinDistanceCounts = new ValueHashStore<int>(16);
}
