using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class ObjectList : VectorList<RealObject>
{
	private readonly RealObject[] _preallocatedElements;

	public ObjectList() : base(1, true) { _preallocatedElements = Elements; }

	public void Reset() { Elements = _preallocatedElements; Capacity = 1; ElementsPreallocated = true; }
}
