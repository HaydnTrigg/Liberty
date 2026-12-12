using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class PhantomController
{
	internal RealObject _realObject;
	internal float _exitPolicyExtraRadius;
	internal VectorList<IPhantomListener> _listeners = new VectorList<IPhantomListener>();
	internal ActiveSet<MinDistanceBase> _setOfMinDistances;
	internal ActiveSet<RealObject> _setOfObjects;
	internal ValueHashStore<int> _minDistanceCountPerObject;

	public ActiveSet<RealObject> GetIntrudingObjects() { return _setOfObjects; }
	public ActiveSet<MinDistanceBase> GetIntrudingMinDistances() { return _setOfMinDistances; }
	public RealObject GetObject() { return _realObject; }

	public bool FullCollision;

	public void AddPhantomListener(IPhantomListener listener)
	{
		_listeners.Add(listener);
	}

	public void RemovePhantomListener(IPhantomListener listener)
	{
		_listeners.Remove(listener);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		for (int listenerIndex = _listeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			IPhantomListener listener = _listeners.ElementAt(listenerIndex);
			listener.PhantomIsGoingToBeDeletedEvent();
		}
		_realObject._controllerPhantom = null;
		_minDistanceCountPerObject?.Delete(); _minDistanceCountPerObject = null;

		_setOfObjects?.Delete(); _setOfObjects = null;

		_setOfMinDistances.Delete();
	}

	internal void MinDistanceEnteredVolume(MinDistance minDistance)
	{
		_setOfMinDistances.AddElement(minDistance);

		if (_setOfObjects != null)
		{
			RealObject otherObject;
			if (minDistance.GetSynapse(0).GetObject() == _realObject)
			{
				otherObject = minDistance.GetSynapse(1).GetObject();
			}
			else
			{
				otherObject = minDistance.GetSynapse(0).GetObject();
			}
			int minDistanceCount = _minDistanceCountPerObject.Find(otherObject);
			if (minDistanceCount != 0)
			{
				_minDistanceCountPerObject.ChangeValue(otherObject, (minDistanceCount + 1));
			}
			else
			{
				_minDistanceCountPerObject.Add(otherObject, 1);
				_setOfObjects.AddElement(otherObject);
			}
		}

		for (int listenerIndex = _listeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			IPhantomListener listener = _listeners.ElementAt(listenerIndex);
			listener.MinDistanceEnteredVolume(this, minDistance);
		}
	}

	internal void MinDistanceLeftVolume(MinDistance minDistance)
	{
		_setOfMinDistances.RemoveElement(minDistance);
		if (_setOfObjects != null)
		{
			RealObject otherObject;
			if (minDistance.GetSynapse(0).GetObject() == _realObject)
			{
				otherObject = minDistance.GetSynapse(1).GetObject();
			}
			else
			{
				otherObject = minDistance.GetSynapse(0).GetObject();
			}
			int minDistanceCount = _minDistanceCountPerObject.Find(otherObject);
			if (minDistanceCount > 1)
			{
				_minDistanceCountPerObject.ChangeValue(otherObject, (minDistanceCount - 1));
			}
			else
			{
				_minDistanceCountPerObject.Remove(otherObject);
				_setOfObjects.RemoveElement(otherObject);
			}
		}

		for (int listenerIndex = _listeners.Count() - 1; listenerIndex >= 0; listenerIndex--)
		{
			IPhantomListener listener = _listeners.ElementAt(listenerIndex);
			listener.MinDistanceLeftVolume(this, minDistance);
		}
	}

	internal PhantomController(RealObject realObject, PhantomTemplate phantomTemplate)
	{
		_setOfMinDistances = new ActiveSet<MinDistanceBase>(16);

		_realObject = realObject;
		if (phantomTemplate.ManageIntrudingObjects)
		{
			_setOfObjects = new ActiveSet<RealObject>(16);
			_minDistanceCountPerObject = new ValueHashStore<int>(16);
		}
		else
		{
			_setOfObjects = null;
			_minDistanceCountPerObject = null;
		}

		if (_realObject.GetMovementState() == MovementType.Static)
		{
			_realObject.SetMovementState(MovementType.StaticPhantom);
			_realObject.GetEnvironment().GetMinDistanceManager().RecheckOctreeElement(_realObject);
		}

		_exitPolicyExtraRadius = phantomTemplate.ExitPolicyExtraRadius;
		FullCollision = phantomTemplate.FullCollision;

		{
			RealSynapse synapse;
			for (synapse = _realObject._invalidSynapses; synapse != null; synapse = synapse.GetNext())
			{
				MinDistance minDistance = synapse.GetMinDistance();
				minDistance.Function = MinDistanceFunction.Phantom;

				MinDistanceEnteredVolume(minDistance);
				minDistance.IsInPhantomSet = true;
			}
		}

		{
			RealSynapse synapse;
			for (synapse = _realObject._exactSynapses; synapse != null; synapse = synapse.GetNext())
			{
				MinDistance minDistance = synapse.GetMinDistance();
				minDistance.Function = MinDistanceFunction.Phantom;

				if (minDistance.GetLength() < 0.0f)
				{
					MinDistanceEnteredVolume(minDistance);
					minDistance.IsInPhantomSet = true;
				}
				else
				{
					minDistance.IsInPhantomSet = false;
				}
			}
		}

		{
			HullManager hullManager = _realObject.GetHullManager();
			MinList sortedSynapses = hullManager.GetSortedSynapses();

			MinListEnumerator listenerEnumerator = new MinListEnumerator(sortedSynapses);
			HullListener listener;
			while ((listener = (HullListener)listenerEnumerator.GetNextElement()) != null)
			{
				if (listener.GetHullElementType() != HullElementType.Polygon) continue;
				RealSynapse synapse = (RealSynapse)listener;

				MinDistance minDistance = synapse.GetMinDistance();
				if (minDistance.Function == MinDistanceFunction.Collision)
				{
					minDistance.Function = MinDistanceFunction.Phantom;
				}
			}
		}
	}
}
