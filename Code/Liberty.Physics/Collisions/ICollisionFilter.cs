using Liberty.Physics.Simulation;

namespace Liberty.Physics.Collisions;

internal interface ICollisionFilter
{
	bool CheckObjectsForCollisionDetection(RealObject firstObject, RealObject secondObject);

	void EnvironmentWillBeDeleted();
}
