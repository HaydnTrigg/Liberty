using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public struct PhysicsGolemParameters
{
	public float ForceFactor, DampFactor, TorqueFactor, AngularDampFactor;
	public Vector MaxForce;
	public float MaxTorque;
	public float MaxDeltaPosition;
	public float MaxDeltaOrientation;
	public bool Remote;
}
