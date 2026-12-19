using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;
using Liberty.Physics.World;

namespace Liberty.Physics.Simulation;

internal class PhantomController
{
	public readonly RealObject PhantomObject;
	public const float ExitPolicyExtraRadius = 0.5f;
	internal PhysicsCollisionState? CollisionState;
	internal IPhysicsPhantomUser? User;
	public readonly SerialSet<MinDistanceBase> IntrudingMinDistances;
	private ValueHashStore<int>? _intruderMinDistanceCounts;

	public bool FullCollision;

	public void Delete()
	{
		PhantomObject.ControllerPhantom = null;
		_intruderMinDistanceCounts?.Delete();
		_intruderMinDistanceCounts = null;

		IntrudingMinDistances.Delete();
	}

	internal void MinDistanceEnteredVolume(MinDistance minDistance)
	{
		IntrudingMinDistances.AddElement(minDistance);

		if (_intruderMinDistanceCounts != null)
		{
			RealObject otherObject;
			if (minDistance.GetSynapse(0).LinkedObject == PhantomObject)
			{
				otherObject = minDistance.GetSynapse(1).LinkedObject;
			}
			else
			{
				otherObject = minDistance.GetSynapse(0).LinkedObject;
			}
			int minDistanceCount = _intruderMinDistanceCounts.Find(otherObject);
			if (minDistanceCount != 0)
			{
				_intruderMinDistanceCounts.ChangeValue(otherObject, (minDistanceCount + 1));
			}
			else
			{
				_intruderMinDistanceCounts.Add(otherObject, 1);
				if (otherObject.ClientData != null)
				{
					User?.ObjectEntered(otherObject.ClientData);
				}
			}
		}

		CollisionState?.MinDistanceEnteredVolume(this, minDistance);
	}

	internal void MinDistanceLeftVolume(MinDistance minDistance)
	{
		IntrudingMinDistances.RemoveElement(minDistance);
		if (_intruderMinDistanceCounts != null)
		{
			RealObject otherObject;
			if (minDistance.GetSynapse(0).LinkedObject == PhantomObject)
			{
				otherObject = minDistance.GetSynapse(1).LinkedObject;
			}
			else
			{
				otherObject = minDistance.GetSynapse(0).LinkedObject;
			}
			int minDistanceCount = _intruderMinDistanceCounts.Find(otherObject);
			if (minDistanceCount > 1)
			{
				_intruderMinDistanceCounts.ChangeValue(otherObject, (minDistanceCount - 1));
			}
			else
			{
				_intruderMinDistanceCounts.Remove(otherObject);
				if (otherObject.ClientData != null)
				{
					User?.ObjectLeft(otherObject.ClientData);
				}
			}
		}

		CollisionState?.MinDistanceLeftVolume(this, minDistance);
	}

	internal PhantomController(RealObject realObject, bool manageIntrudingObjects, bool fullCollision)
	{
		IntrudingMinDistances = new SerialSet<MinDistanceBase>(16);

		PhantomObject = realObject;
		if (manageIntrudingObjects)
		{
			_intruderMinDistanceCounts = new ValueHashStore<int>(16);
		}

		if (PhantomObject.Flags.ObjectMovementState == MovementType.Static)
		{
			PhantomObject.Flags.ObjectMovementState = MovementType.StaticPhantom;
			PhantomObject.Environment.MinDistanceManager.RecheckOctreeElement(PhantomObject);
		}

		FullCollision = fullCollision;

		for (RealSynapse? synapse = PhantomObject.InvalidSynapses; synapse != null; synapse = synapse.GetNext())
		{
			MinDistance minDistance = synapse.GetMinDistance();
			minDistance.Function = MinDistanceFunction.Phantom;

			MinDistanceEnteredVolume(minDistance);
			minDistance.IsInPhantomSet = true;
		}

		for (RealSynapse? synapse = PhantomObject.ExactSynapses; synapse != null; synapse = synapse.GetNext())
		{
			MinDistance minDistance = synapse.GetMinDistance();
			minDistance.Function = MinDistanceFunction.Phantom;

			if (minDistance.Length < 0.0f)
			{
				MinDistanceEnteredVolume(minDistance);
				minDistance.IsInPhantomSet = true;
			}
			else
			{
				minDistance.IsInPhantomSet = false;
			}
		}

		HullManager hullManager = PhantomObject.HullManager;
		MinList sortedSynapses = hullManager.SortedSynapses;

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
