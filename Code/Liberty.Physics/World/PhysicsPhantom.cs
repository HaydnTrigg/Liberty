using System;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.World;

public sealed class PhysicsPhantom : IActiveSetListener<RealObject>
{
	private RealObject? _realObject;
	private PhysicsSurface? _surface;
	private object? _user;

	private PhysicsPhantom(object? user)
	{
		_user = user;
	}

	void IActiveSetListener<RealObject>.ElementAdded(RealObject realObject)
	{
		if (_user != null && realObject.ClientData != null)
		{
			PhysicsCallbacks.PhantomEvent(_user, realObject.ClientData, true);
		}
	}

	void IActiveSetListener<RealObject>.ElementRemoved(RealObject realObject)
	{
		if (_user != null && realObject.ClientData != null)
		{
			PhysicsCallbacks.PhantomEvent(_user, realObject.ClientData, false);
		}
	}

	void IActiveSetListener<RealObject>.ActiveSetIsGoingToBeDeleted()
	{
		_user = null;
	}

	private static void SetupTemplate(RealObjectTemplate objectTemplate, in PhysicsPhantomParameters parameters)
	{
		objectTemplate.SetNoCollisionGroupIdentifier(parameters.Group);
		objectTemplate.PhysicallyUnmovable = parameters.Unmovable;
	}

	private void ConvertToPhantom(in PhysicsPhantomParameters parameters)
	{
		PhantomTemplate phantomTemplate = new();
		phantomTemplate.ManageIntrudingObjects = true;
		phantomTemplate.FullCollision = parameters.FullCollision;
		_realObject!.ConvertToPhantom(phantomTemplate);
		if (_user != null)
		{
			_realObject.GetControllerPhantom().GetIntrudingObjects().AddListener(this);
		}
	}

	public static PhysicsPhantom CreateBox(PhysicsWorld world, in PhysicsPhantomParameters parameters, in Vector extents, object? user)
	{
		RealObjectTemplate objectTemplate = new();
		SetupTemplate(objectTemplate, parameters);

		PhysicsPhantom phantom = new(user);
		Vector[] corners = new Vector[8];
		corners[0] = new Vector(extents.X, extents.Y, extents.Z);
		corners[2] = new Vector(-extents.X, extents.Y, extents.Z);
		corners[4] = new Vector(extents.X, -extents.Y, extents.Z);
		corners[6] = new Vector(extents.X, extents.Y, -extents.Z);
		for (int cornerIndex = 0; cornerIndex < 8; cornerIndex += 2)
		{
			corners[cornerIndex + 1] = new Vector(-corners[cornerIndex].X, -corners[cornerIndex].Y, -corners[cornerIndex].Z);
		}
		phantom._surface = PhysicsSurface.FromConvexPoints(corners);
		PolygonSurfaceManager surfaceManager = new(phantom._surface._compactSurface);
		phantom._realObject = world.CreatePolygon(surfaceManager, objectTemplate, parameters.Position, parameters.Orientation);
		phantom.ConvertToPhantom(parameters);
		return phantom;
	}

	public static PhysicsPhantom CreateBall(PhysicsWorld world, in PhysicsPhantomParameters parameters, float radius, object? user)
	{
		RealObjectTemplate objectTemplate = new();
		SetupTemplate(objectTemplate, parameters);

		PhysicsPhantom phantom = new(user);
		phantom._realObject = world.CreateBall(radius, objectTemplate, parameters.Position, parameters.Orientation);
		phantom.ConvertToPhantom(parameters);
		return phantom;
	}

	public static PhysicsPhantom CreateShape(PhysicsWorld world, in PhysicsPhantomParameters parameters, PhysicsSurface surface, object? user)
	{
		PhysicsPhantom phantom = new(user);
		RealObjectTemplate objectTemplate = new();
		SetupTemplate(objectTemplate, parameters);
		surface.AddReference();
		phantom._surface = surface;
		PolygonSurfaceManager surfaceManager = new(surface._compactSurface);
		phantom._realObject = world.CreatePolygon(surfaceManager, objectTemplate, parameters.Position, parameters.Orientation);
		phantom.ConvertToPhantom(parameters);
		return phantom;
	}

	public void Destroy()
	{
		_realObject!.GetControllerPhantom().GetIntrudingObjects().RemoveListener(this);
		if (_realObject != null)
		{
			_realObject.DeleteSilently();
		}
		if (_surface != null)
		{
			_surface.Release();
		}
	}

	public void Attach(PhysicsBody body, float distance)
	{
		ObjectAttacher.AttachObject(body._realObject, _realObject!, distance);
	}

	public void Detach(string group)
	{
		RealObjectTemplate objectTemplate = new();
		objectTemplate.SetNoCollisionGroupIdentifier(group);
		objectTemplate.PhysicallyUnmovable = true;
		objectTemplate.DefaultMaterial = PhysicsWorld.s_material;
		ObjectAttacher.DetachObject(_realObject!, objectTemplate);
	}

	public Vector GetPosition()
	{
		FloatQuaternion orientation = default;
		FloatPoint point = default;
		_realObject!.GetWorldFromObjectRotationAt(ref orientation, ref point);
		return PhysicsMath.ToVector(point);
	}

	public void SetPosition(in Vector position)
	{
		FloatPoint point = default;
		PhysicsMath.ToPhysics(ref point, position);
		FloatQuaternion orientation = default;
		FloatPoint oldPosition = default;
		_realObject!.GetWorldFromObjectRotationAt(ref orientation, ref oldPosition);
		_realObject.BeamObjectToNewPosition(in orientation, in point, false);
	}

	public bool GetCollision()
	{
		return _realObject!.IsCollisionDetectionEnabled();
	}

	public void SetCollision(bool enable)
	{
		_realObject!.EnableCollisionDetection(enable);
	}

	public int GetIntruders(Span<PhysicsIntruder> intruders)
	{
		RealObject phantomObject = _realObject!;
		if (phantomObject.GetObjectType() != ObjectType.Ball)
		{
			return 0;
		}

		FloatPoint center = default;
		phantomObject.GetGeometricCenterWorldSpace(ref center);
		ActiveSet<MinDistanceBase> intrudingMinDistances = phantomObject.GetControllerPhantom().GetIntrudingMinDistances();
		int count = 0;
		SerialSetEnumerator<MinDistanceBase> enumerator = new(intrudingMinDistances);
		MinDistanceBase? minDistance;
		while ((minDistance = enumerator.GetNextElement(intrudingMinDistances)) != null)
		{
			RealSynapse synapse = GetSynapse(minDistance, GetSynapse(minDistance, 0).GetObject() == phantomObject ? 1 : 0);
			RealObject otherObject = synapse.GetObject();
			if (otherObject.GetControllerPhantom() != null)
			{
				continue;
			}

			if (count < intruders.Length)
			{
				FloatPoint point = default;
				CalculateClosestPointOnSynapse(in center, synapse, ref point);
				FloatPoint centerToPoint = default;
				centerToPoint.Subtract(in point, in center);

				ref PhysicsIntruder intruder = ref intruders[count];
				intruder = default;
				intruder.User = otherObject.ClientData;
				intruder.ClosestPoint = PhysicsMath.ToVector(point);
				intruder.SquaredDistance = centerToPoint.SquaredLength();
			}
			count++;
		}
		return count;
	}

	private static RealSynapse GetSynapse(MinDistanceBase minDistance, int synapseIndex)
	{
		return (RealSynapse)minDistance.GetMinDistanceSynapse(synapseIndex);
	}

	private static void CalculateClosestPointOnSynapse(in FloatPoint point, RealSynapse synapse, ref FloatPoint closest)
	{
		ObjectCache cache = synapse.GetObject().GetCacheObject();

		switch (synapse.GetStatus())
		{
		case SynapsePolygonStatus.Point:
			cache.TransformPositionToWorldCoords(in synapse.GetEdge().GetStartPoint(synapse.GetLedge()), ref closest);
			break;

		case SynapsePolygonStatus.Edge:
		{
			CompactEdge edge = synapse.GetEdge();
			FloatPoint edgeStart = default, edgeEnd = default;
			cache.TransformPositionToWorldCoords(in edge.GetStartPoint(synapse.GetLedge()), ref edgeStart);
			cache.TransformPositionToWorldCoords(in edge.GetOpposite().GetStartPoint(synapse.GetLedge()), ref edgeEnd);
			ShortestDistanceUtility.FindClosestPointOnEdge(in point, in edgeStart, in edgeEnd, ref closest);
			break;
		}

		case SynapsePolygonStatus.Triangle:
		{
			CompactLedge ledge = synapse.GetLedge();
			CompactTriangle triangle = synapse.GetEdge().GetTriangle();
			FloatPoint firstCorner = default, secondCorner = default, thirdCorner = default;
			cache.TransformPositionToWorldCoords(in triangle.GetEdge(0).GetStartPoint(ledge), ref firstCorner);
			cache.TransformPositionToWorldCoords(in triangle.GetEdge(1).GetStartPoint(ledge), ref secondCorner);
			cache.TransformPositionToWorldCoords(in triangle.GetEdge(2).GetStartPoint(ledge), ref thirdCorner);
			ShortestDistanceUtility.FindClosestPointOnTriangle(in point, in firstCorner, in secondCorner, in thirdCorner, ref closest);
			break;
		}

		case SynapsePolygonStatus.Ball:
		{
			RealObject ball = synapse.GetObject();
			closest.Set(in ball.GetCore().GetWorldFromCorePsi().Translation);
			FloatPoint direction = default;
			direction.Subtract(in closest, in point);
			direction.Normalize();
			closest.AddMultiple(in closest, in direction, -ball.GetGeometricRadius());
			break;
		}

		default:
			Log.Error($"CalculateClosestPointOnSynapse: unknown synapse status ({(int)synapse.GetStatus()}).");
			closest.SetToZero();
			break;
		}
		cache.RemoveReference();
	}
}
