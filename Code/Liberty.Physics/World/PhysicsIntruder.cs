using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public struct PhysicsIntruder
{
	public IPhysicsObjectUser? User;
	public Vector ClosestPoint;
	public float SquaredDistance;
}
