using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class ObjectList128 : VectorList<RealObject>
{
	public ObjectList128() : base(128, true) { }
}
