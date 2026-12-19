namespace Liberty.Physics.Replay;

internal enum Callback : byte
{
	Filter, ObjectEvent, Collision, PhantomEvent, PartPresent, ControllerStep, RemotePredict,
	Count,
}
