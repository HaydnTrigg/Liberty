using Liberty.Engine.Mathematics;

namespace Liberty.Physics.World;

public static class PhysicsCallbacks
{
	private static PhysicsCallbackTable? s_table;

	public static void Set(PhysicsCallbackTable callbacks)
	{
		s_table = callbacks;
	}

	internal static bool Filter(object? firstUser, object? secondUser) => s_table!.Filter(firstUser, secondUser);

	internal static void ObjectEvent(object? worldUser, object? user, PhysicsObjectEvent objectEvent) => s_table!.ObjectEvent(worldUser, user, objectEvent);

	internal static void Collision(object? worldUser, in PhysicsCollision collision) => s_table!.Collision(worldUser, in collision);

	internal static void PhantomEvent(object? phantomUser, object? objectUser, bool entered) =>
		s_table!.PhantomEvent(phantomUser, objectUser, entered);

	internal static bool PartPresent(object? shapeUser, uint part) => s_table!.PartPresent(shapeUser, part);

	internal static void ControllerStep(object? controllerUser, float deltaTime) => s_table!.ControllerStep(controllerUser, deltaTime);

	internal static void RemotePredict(object? golemUser, float deltaTime, out Vector position, out Vector velocity, out Quaternion orientation) =>
		s_table!.RemotePredict(golemUser, deltaTime, out position, out velocity, out orientation);
}
