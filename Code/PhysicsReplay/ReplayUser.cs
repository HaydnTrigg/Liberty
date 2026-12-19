using Liberty.Engine.Mathematics;
using Liberty.Physics.World;

namespace Liberty.Physics.Replay;

internal sealed record ReplayUser(Replay Replay, nint Address) : IPhysicsWorldUser, IPhysicsObjectUser, IPhysicsPhantomUser,
	IPhysicsControllerUser, IPhysicsGolemUser
{
	public bool CanCollide(IPhysicsObjectUser? first, IPhysicsObjectUser? second) => Replay.CanCollide(first, second);

	public void ObjectChanged(IPhysicsObjectUser? user, PhysicsObjectEvent objectEvent) => Replay.ObjectChanged(this, user, objectEvent);

	public void Collided(in PhysicsCollision collision) => Replay.Collided(this, in collision);

	public bool HasPart(uint part) => Replay.HasPart(this, part);

	public void ObjectEntered(IPhysicsObjectUser user) => Replay.PhantomCrossed(this, user, true);

	public void ObjectLeft(IPhysicsObjectUser user) => Replay.PhantomCrossed(this, user, false);

	public void Simulate(float deltaTime) => Replay.Simulate(this, deltaTime);

	public void Predict(float deltaTime, out Vector position, out Vector velocity, out Quaternion orientation) =>
		Replay.Predict(this, deltaTime, out position, out velocity, out orientation);
}
