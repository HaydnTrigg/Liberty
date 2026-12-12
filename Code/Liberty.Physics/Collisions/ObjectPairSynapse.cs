using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class ObjectPairSynapse : HullListener
{
	internal RealObject _realObject;
	internal ObjectPairWatcher _watcher;

	internal ObjectPairSynapse() {; }

	public void Delete() => Destruct();

	public override HullElementType GetHullElementType() { return HullElementType.ObjectPairWatcher; }

	public override void HullLimitExceededEvent(float hullIntrusionValue)
	{
		_watcher.HullLimitExceededEvent();
	}

	public override void HullManagerIsGoingToBeDeletedEvent()
	{
		_watcher.HullManagerIsGoingToBeDeletedEvent();
	}

	protected virtual void Destruct()
	{
		_realObject.GetHullManager().RemoveSynapse(this);
	}

	internal void InitializeObjectPairSynapse(ObjectPairWatcher watcher, RealObject realObject)
	{
		HullManager hullManager = realObject.GetHullManager();
		_realObject = realObject;
		hullManager.InsertSynapse(this, realObject.GetEnvironment().GetCurrentTime(), NumericLimits.FloatMax);
		_watcher = watcher;
	}
}
