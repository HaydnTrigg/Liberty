namespace Liberty.Physics.Collisions;

internal enum RaySolverFlags
{
	All = 0,
	IgnorePhantoms = 1,
	IgnoreMovingObjects = 2,
	IgnoreStaticObjects = 4,
}
