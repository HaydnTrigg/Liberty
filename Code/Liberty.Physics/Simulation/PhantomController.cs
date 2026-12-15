using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class PhantomController
{
	internal RealObject _realObject;
	internal float _exitPolicyExtraRadius;
	internal VectorList<IPhantomListener> _listeners = new VectorList<IPhantomListener>();
	internal ActiveSet<MinDistanceBase> _setOfMinDistances;
	private IntrudingObjectSet? _intruders;

	public ActiveSet<RealObject> GetIntrudingObjects() { return _intruders?.Objects ?? throw new InvalidOperationException("The phantom keeps no set of intruding objects."); }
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
		_intruders?.MinDistanceCounts.Delete();
		_intruders?.Objects.Delete();
		_intruders = null;

		_setOfMinDistances.Delete();
	}

	internal void MinDistanceEnteredVolume(MinDistance minDistance)
	{
		_setOfMinDistances.AddElement(minDistance);

		if (_intruders != null)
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
			int minDistanceCount = _intruders.MinDistanceCounts.Find(otherObject);
			if (minDistanceCount != 0)
			{
				_intruders.MinDistanceCounts.ChangeValue(otherObject, (minDistanceCount + 1));
			}
			else
			{
				_intruders.MinDistanceCounts.Add(otherObject, 1);
				_intruders.Objects.AddElement(otherObject);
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
		if (_intruders != null)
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
			int minDistanceCount = _intruders.MinDistanceCounts.Find(otherObject);
			if (minDistanceCount > 1)
			{
				_intruders.MinDistanceCounts.ChangeValue(otherObject, (minDistanceCount - 1));
			}
			else
			{
				_intruders.MinDistanceCounts.Remove(otherObject);
				_intruders.Objects.RemoveElement(otherObject);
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
			_intruders = new IntrudingObjectSet();
		}

		if (_realObject.GetMovementState() == MovementType.Static)
		{
			_realObject.SetMovementState(MovementType.StaticPhantom);
			_realObject.GetEnvironment().GetMinDistanceManager().RecheckOctreeElement(_realObject);
		}

		_exitPolicyExtraRadius = phantomTemplate.ExitPolicyExtraRadius;
		FullCollision = phantomTemplate.FullCollision;

		{
			RealSynapse? synapse;
			for (synapse = _realObject._invalidSynapses; synapse != null; synapse = synapse.GetNext())
			{
				MinDistance minDistance = synapse.GetMinDistance();
				minDistance.Function = MinDistanceFunction.Phantom;

				MinDistanceEnteredVolume(minDistance);
				minDistance.IsInPhantomSet = true;
			}
		}

		{
			RealSynapse? synapse;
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
			HullListener? listener;
			while ((listener = (HullListener?)listenerEnumerator.GetNextElement()) != null)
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
