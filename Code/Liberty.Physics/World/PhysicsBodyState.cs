using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

internal struct PhysicsBodyState
{
	public Vector Position;
	public Vector Speed;
	public Vector RotationSpeedCoreSpace;
	public Quaternion Orientation;
	public bool Moving;
}
