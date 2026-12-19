using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.World;

public sealed class PhysicsCollisionState
{
	private int _intruderCount;
	private readonly bool _phantomPhysics;

	public PhysicsCollisionState(bool phantomPhysics) => _phantomPhysics = phantomPhysics;

	internal void MinDistanceEnteredVolume(PhantomController phantom, MinDistanceBase minDistance)
	{
		if (CountsAsIntruder(phantom, minDistance))
		{
			_intruderCount++;
		}
	}

	internal void MinDistanceLeftVolume(PhantomController phantom, MinDistanceBase minDistance)
	{
		if (CountsAsIntruder(phantom, minDistance))
		{
			if (--_intruderCount < 0)
			{
				Log.Error("Negative intruder count!");
			}
		}
	}

	private static RealObject GetOtherObject(RealObject realObject, MinDistanceBase minDistance)
	{
		RealObject[] objects = new RealObject[2];
		minDistance.GetObjects(objects);
		return Equals(realObject.ClientData, objects[0].ClientData) ? objects[1] : objects[0];
	}

	private static bool CountsAsIntruder(PhantomController phantom, MinDistanceBase minDistance)
	{
		RealObject otherObject = GetOtherObject(phantom.PhantomObject, minDistance);
		if (otherObject.ClientData == null)
		{
			return false;
		}
		MovementType otherState = otherObject.Flags.ObjectMovementState;
		return phantom.PhantomObject.Flags.ObjectMovementState != MovementType.StaticPhantom ||
			(otherState != MovementType.Static && otherState != MovementType.StaticPhantom);
	}

	public void Destroy(PhysicsBody? body)
	{
		if (body?._realObject.ControllerPhantom is { } phantom && phantom.CollisionState == this)
		{
			phantom.CollisionState = null;
		}
	}

	public void Enable(PhysicsBody body, bool enable, bool force)
	{
		RealObject realObject = body._realObject;
		bool enabled = realObject.Flags.CollisionDetectionEnabled;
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
			if (realObject.ControllerPhantom != null)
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
			if (realObject.ControllerPhantom == null)
			{
				realObject.ConvertToPhantom(manageIntrudingObjects: false, fullCollision: true).CollisionState = this;
			}
			realObject.EnableCollisionDetection(true);

			if (realObject.ControllerPhantom != null && !_phantomPhysics && realObject.Flags.CollisionDetectionEnabled &&
				_intruderCount == 0)
			{
				realObject.ConvertPhantomToObject();
			}
		}
	}

	public bool IsDesired(PhysicsBody body) => body._realObject.Flags.CollisionDetectionEnabled;

	internal bool IsActual(PhysicsBody body)
	{
		RealObject realObject = body._realObject;
		return realObject.Flags.CollisionDetectionEnabled && realObject.ControllerPhantom == null;
	}

	public void Update(PhysicsBody body)
	{
		RealObject realObject = body._realObject;
		if (realObject.ControllerPhantom != null && !_phantomPhysics && realObject.Flags.CollisionDetectionEnabled)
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

	internal int GetIntruderUsers(PhysicsBody body, Span<IPhysicsObjectUser?> users)
	{
		RealObject realObject = body._realObject;
		int count = 0;
		if (realObject.ControllerPhantom is { } phantom)
		{
			SerialSet<MinDistanceBase> intrudingMinDistances = phantom.IntrudingMinDistances;
			for (int minDistanceIndex = 0; minDistanceIndex < intrudingMinDistances.SlotCount(); minDistanceIndex++)
			{
				if (intrudingMinDistances.ElementAt(minDistanceIndex) is MinDistanceBase minDistance)
				{
					IPhysicsObjectUser? user = GetOtherObject(realObject, minDistance).ClientData;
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
