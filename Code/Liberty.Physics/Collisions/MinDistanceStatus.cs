namespace Liberty.Physics.Collisions;

internal enum MinDistanceStatus
{
	Uninitialized = 0,
	Invalid = 2,
	Exact = 3,
	HullRecursive = 4,
	Hull = 5,
}
