namespace Liberty.Physics.Collisions;

internal enum MinDistanceRecalculationType
{
	Uninitialized = 0,
	Success = 1,
	EndlessLoop = 2,
	Backside = 3,
	AlreadyCalculated = 4,
}
