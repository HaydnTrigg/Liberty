using System;

namespace Liberty.Physics.Collisions;

[Flags]
internal enum ClipFlags
{
	Left = 1,
	Right = 2,
	Above = 4,
	Below = 8,
	Front = 16,
	Behind = 32,
}
