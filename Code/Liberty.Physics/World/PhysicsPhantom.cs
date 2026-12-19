using System;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.SurfaceManagers;
using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.World;

public sealed class PhysicsPhantom : IDisposable
{
	private readonly RealObject _realObject;
	private readonly PhantomController _controller;

	private PhysicsPhantom(IPhysicsPhantomUser? user, RealObject realObject, in PhysicsPhantomParameters parameters)
	{
		_realObject = realObject;
		_controller = realObject.ConvertToPhantom(manageIntrudingObjects: true, parameters.FullCollision);
		_controller.User = user;
	}

	public static PhysicsPhantom CreateBall(PhysicsWorld world, in PhysicsPhantomParameters parameters, float radius, IPhysicsPhantomUser? user)
	{
		RealObject realObject = world.CreateBall(radius, new RealObjectTemplate(parameters.Group, parameters.Unmovable), parameters.Position,
			parameters.Orientation);
		return new PhysicsPhantom(user, realObject, parameters);
	}

	public static PhysicsPhantom CreateShape(PhysicsWorld world, in PhysicsPhantomParameters parameters, PhysicsSurface surface, IPhysicsPhantomUser? user)
	{
		PolygonSurfaceManager surfaceManager = new(surface.CompactSurface);
		RealObject realObject = world.CreatePolygon(surfaceManager, new RealObjectTemplate(parameters.Group, parameters.Unmovable), parameters.Position,
			parameters.Orientation);
		return new PhysicsPhantom(user, realObject, parameters);
	}

	public void Dispose()
	{
		_controller.User = null;
		_realObject.DeleteSilently();
	}

	public void Attach(PhysicsBody body, float distance) => ObjectAttacher.AttachObject(body._realObject, _realObject, distance);

	public void Detach(CollisionGroup group) => ObjectAttacher.DetachObject(_realObject, new RealObjectTemplate(group, unmovable: true));

	public Vector Position
	{
		get
		{
			FloatQuaternion orientation = default;
			FloatPoint point = default;
			_realObject.GetWorldFromObjectRotationAt(ref orientation, ref point);
			return point;
		}
		set
		{
			FloatPoint point = value;
			FloatQuaternion orientation = default;
			FloatPoint oldPosition = default;
			_realObject.GetWorldFromObjectRotationAt(ref orientation, ref oldPosition);
			_realObject.BeamObjectToNewPosition(in orientation, in point, false);
		}
	}

	public bool CollisionEnabled
	{
		get => _realObject.Flags.CollisionDetectionEnabled;
		set => _realObject.EnableCollisionDetection(value);
	}

	public int GetIntruders(Span<PhysicsIntruder> intruders)
	{
		RealObject phantomObject = _realObject;
		if (phantomObject.Type != ObjectType.Ball)
		{
			return 0;
		}

		FloatPoint center = default;
		phantomObject.GetGeometricCenterWorldSpace(ref center);
		SerialSet<MinDistanceBase> intrudingMinDistances = _controller.IntrudingMinDistances;
		int count = 0;
		SerialSetEnumerator<MinDistanceBase> enumerator = new(intrudingMinDistances);
		MinDistanceBase? minDistance;
		while ((minDistance = enumerator.GetNextElement(intrudingMinDistances)) != null)
		{
			RealSynapse synapse = GetSynapse(minDistance, GetSynapse(minDistance, 0).LinkedObject == phantomObject ? 1 : 0);
			RealObject otherObject = synapse.LinkedObject;
			if (otherObject.ControllerPhantom != null)
			{
				continue;
			}

			if (count < intruders.Length)
			{
				FloatPoint point = default;
				CalculateClosestPointOnSynapse(in center, synapse, ref point);
				FloatPoint centerToPoint = point - center;

				ref PhysicsIntruder intruder = ref intruders[count];
				intruder = default;
				intruder.User = otherObject.ClientData;
				intruder.ClosestPoint = point;
				intruder.SquaredDistance = centerToPoint.SquaredLength();
			}
			count++;
		}
		return count;
	}

	private static RealSynapse GetSynapse(MinDistanceBase minDistance, int synapseIndex) =>
		(RealSynapse)minDistance.GetMinDistanceSynapse(synapseIndex);

	private static void CalculateClosestPointOnSynapse(in FloatPoint point, RealSynapse synapse, ref FloatPoint closest)
	{
		ObjectCache cache = synapse.LinkedObject.GetCacheObject();

		switch (synapse.Status)
		{
		case SynapsePolygonStatus.Point:
			cache.TransformPositionToWorldCoords(in synapse.Edge.GetStartPoint(synapse.Ledge), ref closest);
			break;

		case SynapsePolygonStatus.Edge:
		{
			CompactEdge edge = synapse.Edge;
			FloatPoint edgeStart = default, edgeEnd = default;
			cache.TransformPositionToWorldCoords(in edge.GetStartPoint(synapse.Ledge), ref edgeStart);
			cache.TransformPositionToWorldCoords(in edge.Opposite.GetStartPoint(synapse.Ledge), ref edgeEnd);
			ShortestDistanceUtility.FindClosestPointOnEdge(in point, in edgeStart, in edgeEnd, ref closest);
			break;
		}

		case SynapsePolygonStatus.Triangle:
		{
			CompactLedge ledge = synapse.Ledge;
			CompactTriangle triangle = synapse.Edge.Triangle;
			FloatPoint firstCorner = default, secondCorner = default, thirdCorner = default;
			cache.TransformPositionToWorldCoords(in triangle.GetEdge(0).GetStartPoint(ledge), ref firstCorner);
			cache.TransformPositionToWorldCoords(in triangle.GetEdge(1).GetStartPoint(ledge), ref secondCorner);
			cache.TransformPositionToWorldCoords(in triangle.GetEdge(2).GetStartPoint(ledge), ref thirdCorner);
			ShortestDistanceUtility.FindClosestPointOnTriangle(in point, in firstCorner, in secondCorner, in thirdCorner, ref closest);
			break;
		}

		case SynapsePolygonStatus.Ball:
		{
			RealObject ball = synapse.LinkedObject;
			closest.Set(in ball.PhysicalCore.WorldFromCoreLastPsi.Translation);
			FloatPoint direction = closest - point;
			direction.Normalize();
			closest.AddMultiple(in closest, in direction, -ball.GetGeometricRadius());
			break;
		}

		default:
			Log.Error($"CalculateClosestPointOnSynapse: unknown synapse status ({(int)synapse.Status}).");
			closest.SetToZero();
			break;
		}
		cache.RemoveReference();
	}
}
