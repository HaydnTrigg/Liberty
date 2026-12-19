using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class ObjectPairSynapse : HullListener
{
	internal readonly RealObject _realObject;
	internal readonly ObjectPairWatcher _watcher;

	public override HullElementType GetHullElementType() => HullElementType.ObjectPairWatcher;

	public override void HullLimitExceededEvent(float hullIntrusionValue) => _watcher.HullLimitExceededEvent();

	public override void HullManagerIsGoingToBeDeletedEvent() => _watcher.HullManagerIsGoingToBeDeletedEvent();

	public void Delete() => _realObject.HullManager.RemoveSynapse(this);

	internal ObjectPairSynapse(ObjectPairWatcher watcher, RealObject realObject)
	{
		HullManager hullManager = realObject.HullManager;
		_realObject = realObject;
		hullManager.InsertSynapse(this, realObject.Environment.CurrentTime, NumericLimits.FloatMax);
		_watcher = watcher;
	}
}
