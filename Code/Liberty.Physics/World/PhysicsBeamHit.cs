using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public struct PhysicsBeamHit
{
	public IPhysicsObjectUser? User;
	public uint Part;
	public float Distance;
	public Vector NormalWorldSpace;
	public Vector SurfaceSpeedWorldSpace;
}
