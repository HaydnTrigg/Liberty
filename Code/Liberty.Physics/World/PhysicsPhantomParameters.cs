using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public struct PhysicsPhantomParameters
{
	public Vector Position;
	public Quaternion Orientation;
	public string Group;
	public bool Unmovable;
	public bool FullCollision;
}
