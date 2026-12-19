using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public struct PhysicsBodyParameters
{
	public float Mass;
	public float LinearDamping;
	public Vector AngularDamping;
	public bool Unmovable;
	public CollisionGroup Group;
	public bool HasInertia;
	public Vector Inertia;
	public bool MassCenterAtOrigin;
}
