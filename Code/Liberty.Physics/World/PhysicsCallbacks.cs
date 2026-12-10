using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Physics;

public delegate void PhysicsCollisionCallback(object? worldUser, in PhysicsCollision collision);

public delegate void PhysicsRemotePredict(object? golemUser, float delta, out Vector position, out Vector velocity,
	out Quaternion orientation);

public sealed class PhysicsCallbackTable(Func<object?, object?, bool> filter, Action<object?, object?, PhysicsObjectEvent> objectEvent,
	PhysicsCollisionCallback collision, Action<object?, object?, bool> phantomEvent, Func<object?, uint, bool> partPresent,
	Action<object?, float> controllerStep, PhysicsRemotePredict remotePredict)
{
	public Func<object?, object?, bool> Filter { get; } = filter;
	public Action<object?, object?, PhysicsObjectEvent> ObjectEvent { get; } = objectEvent;
	public PhysicsCollisionCallback Collision { get; } = collision;
	public Action<object?, object?, bool> PhantomEvent { get; } = phantomEvent;
	public Func<object?, uint, bool> PartPresent { get; } = partPresent;
	public Action<object?, float> ControllerStep { get; } = controllerStep;
	public PhysicsRemotePredict RemotePredict { get; } = remotePredict;
}

public static class PhysicsCallbacks
{
	private static PhysicsCallbackTable? table;

	public static void Set(PhysicsCallbackTable callbacks)
	{
		table = callbacks;
	}

	internal static bool Filter(object? userA, object? userB) => table!.Filter(userA, userB);

	internal static void ObjectEvent(object? worldUser, object? user, PhysicsObjectEvent e) => table!.ObjectEvent(worldUser, user, e);

	internal static void Collision(object? worldUser, in PhysicsCollision c) => table!.Collision(worldUser, in c);

	internal static void PhantomEvent(object? phantomUser, object? objectUser, bool entered) =>
		table!.PhantomEvent(phantomUser, objectUser, entered);

	internal static bool PartPresent(object? shapeUser, uint part) => table!.PartPresent(shapeUser, part);

	internal static void ControllerStep(object? controllerUser, float delta) => table!.ControllerStep(controllerUser, delta);

	internal static void RemotePredict(object? golemUser, float delta, out Vector position, out Vector velocity, out Quaternion orientation) =>
		table!.RemotePredict(golemUser, delta, out position, out velocity, out orientation);
}
