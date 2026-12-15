using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public struct PhysicsRayHit
{
	public IPhysicsObjectUser? User;
	public float Distance;
	public Vector NormalObjectSpace;
	public uint Part;
}
