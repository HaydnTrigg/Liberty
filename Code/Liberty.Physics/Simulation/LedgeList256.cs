using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class LedgeList256 : BigVectorList<CompactLedge>
{
	public LedgeList256() : base(256) { }
}
