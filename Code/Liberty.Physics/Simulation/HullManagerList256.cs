using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class HullManagerList256 : VectorList<HullManagerBase>
{
	public HullManagerList256() : base(256, true) { }
}
