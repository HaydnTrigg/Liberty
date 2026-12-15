namespace Liberty.Physics.Collisions;

internal enum MinDistanceRecalculationType
{
	Uninitialized,
	Success,
	EndlessLoop,
	Backside,
	AlreadyCalculated,
}
