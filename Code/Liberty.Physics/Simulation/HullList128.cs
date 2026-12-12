using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class HullList128 : VectorList<HullManagerBase>
{
	public HullList128() : base(128, true) { }
}
