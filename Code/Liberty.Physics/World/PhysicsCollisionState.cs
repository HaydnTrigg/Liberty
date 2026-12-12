using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.World;

public sealed class PhysicsCollisionState : IPhantomListener
{
	private int _intruderCount;
	private readonly bool _phantomPhysics;

	public PhysicsCollisionState(bool phantomPhysics)
	{
		_phantomPhysics = phantomPhysics;
	}

	void IPhantomListener.MinDistanceEnteredVolume(PhantomController phantom, MinDistanceBase minDistance)
	{
		if (CountsAsIntruder(phantom, minDistance))
		{
			_intruderCount++;
		}
	}

	void IPhantomListener.MinDistanceLeftVolume(PhantomController phantom, MinDistanceBase minDistance)
	{
		if (CountsAsIntruder(phantom, minDistance))
		{
			if (--_intruderCount < 0)
			{
				Log.Error("Negative intruder count!");
			}
		}
	}

	void IPhantomListener.PhantomIsGoingToBeDeletedEvent()
	{
	}

	private static RealObject GetOtherObject(RealObject realObject, MinDistanceBase minDistance)
	{
		RealObject[] objects = new RealObject[2];
		minDistance.GetObjects(objects);
		return Equals(realObject.ClientData, objects[0].ClientData) ? objects[1] : objects[0];
	}

	private static bool CountsAsIntruder(PhantomController phantom, MinDistanceBase minDistance)
	{
		RealObject otherObject = GetOtherObject(phantom.GetObject(), minDistance);
		if (otherObject.ClientData == null)
		{
			return false;
		}
		MovementType otherState = otherObject.GetMovementState();
		return phantom.GetObject().GetMovementState() != MovementType.StaticPhantom ||
			(otherState != MovementType.Static && otherState != MovementType.StaticPhantom);
	}

	public void Destroy(PhysicsBody? body)
	{
		if (body != null && body._realObject.GetControllerPhantom() != null)
		{
			body._realObject.GetControllerPhantom().RemovePhantomListener(this);
		}
	}

	public void Enable(PhysicsBody body, bool enable, bool force)
	{
		RealObject realObject = body._realObject;
		bool enabled = realObject.IsCollisionDetectionEnabled();
		if (!enable)
		{
			if (enabled)
			{
				realObject.EnableCollisionDetection(false);
				_intruderCount = 0;
			}
			return;
		}

		if (!force && !_phantomPhysics)
		{
			if (realObject.GetControllerPhantom() != null)
			{
				realObject.ConvertPhantomToObject();
				_intruderCount = 0;
			}
			if (!enabled)
			{
				realObject.EnableCollisionDetection(true);
			}
		}
		else if (!enabled)
		{
			if (realObject.GetControllerPhantom() == null)
			{
				PhantomTemplate phantomTemplate = new();
				phantomTemplate.FullCollision = true;
				realObject.ConvertToPhantom(phantomTemplate);
				realObject.GetControllerPhantom().AddPhantomListener(this);
			}
			realObject.EnableCollisionDetection(true);

			if (realObject.GetControllerPhantom() != null && !_phantomPhysics && realObject.IsCollisionDetectionEnabled() &&
				_intruderCount == 0)
			{
				realObject.ConvertPhantomToObject();
			}
		}
	}

	public bool IsDesired(PhysicsBody body)
	{
		return body._realObject.IsCollisionDetectionEnabled();
	}

	public bool IsActual(PhysicsBody body)
	{
		RealObject realObject = body._realObject;
		return realObject.IsCollisionDetectionEnabled() && realObject.GetControllerPhantom() == null;
	}

	public void Update(PhysicsBody body)
	{
		RealObject realObject = body._realObject;
		if (realObject.GetControllerPhantom() != null && !_phantomPhysics && realObject.IsCollisionDetectionEnabled())
		{
			if (_intruderCount == 0)
			{
				realObject.ConvertPhantomToObject();
			}
			else
			{
			}
		}
	}

	public int GetIntruderUsers(PhysicsBody body, Span<object?> users)
	{
		RealObject realObject = body._realObject;
		int count = 0;
		if (realObject.GetControllerPhantom() != null)
		{
			ActiveSet<MinDistanceBase> intrudingMinDistances = realObject.GetControllerPhantom().GetIntrudingMinDistances();
			for (int minDistanceIndex = 0; minDistanceIndex < intrudingMinDistances.SlotCount(); minDistanceIndex++)
			{
				if (intrudingMinDistances.ElementAt(minDistanceIndex) is MinDistanceBase minDistance)
				{
					object? user = GetOtherObject(realObject, minDistance).ClientData;
					if (user != null)
					{
						if (count < users.Length)
						{
							users[count] = user;
						}
						count++;
					}
				}
			}
		}
		return count;
	}
}
