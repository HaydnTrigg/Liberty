using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public delegate void PhysicsRemotePredict(object? golemUser, float deltaTime, out Vector position, out Vector velocity,
	out Quaternion orientation);
