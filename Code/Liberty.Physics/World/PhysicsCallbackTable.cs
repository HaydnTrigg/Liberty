using System;

namespace Liberty.Physics.World;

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
