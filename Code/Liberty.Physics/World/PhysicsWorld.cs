using System;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Collisions;
using Liberty.Physics.CompactBuilder;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.World;

public sealed class PhysicsWorld : ICollisionFilter, IObjectListener, ICollisionListener
{
	internal static Material? s_material;

	private static int s_worldCount;

	internal PhysicsEnvironment? _environment;
	private PhysicsEnvironment Environment => _environment ?? throw new InvalidOperationException("The world was destroyed.");
	private readonly IPhysicsWorldUser _user;
	private readonly double _minTimeBetweenCollisions;
	private readonly CollisionGroupFilter _groupFilter = new();

	private PhysicsWorld(IPhysicsWorldUser user, double minTimeBetweenCollisions)
	{
		_user = user;
		_minTimeBetweenCollisions = minTimeBetweenCollisions;
	}

	public static int RandomSeed
	{
		get => PhysicsRandom.GetSeed();
		set => PhysicsRandom.SetSeed(value);
	}

	void IObjectListener.EventObjectDeleted(ObjectEvent objectEvent)
	{
		_user.ObjectChanged(objectEvent.RealObject.ClientData, PhysicsObjectEvent.Deleted);
	}

	void IObjectListener.EventObjectRevived(ObjectEvent objectEvent)
	{
		_user.ObjectChanged(objectEvent.RealObject.ClientData, PhysicsObjectEvent.Revived);
	}

	void IObjectListener.EventObjectFrozen(ObjectEvent objectEvent)
	{
		_user.ObjectChanged(objectEvent.RealObject.ClientData, PhysicsObjectEvent.Frozen);
	}

	void ICollisionListener.EventPostCollision(CollisionEvent collisionEvent)
	{
		if (collisionEvent.TimeSinceLastCollision <= _minTimeBetweenCollisions)
		{
			return;
		}

		ContactSituation situation = collisionEvent.ContactSituation;
		PhysicsCollision collision = default;
		collision.FirstUser = situation.Objects[0].ClientData;
		collision.SecondUser = situation.Objects[1].ClientData;
		if (collision.FirstUser != null && collision.SecondUser != null)
		{
			CompactEdge edge = situation.CompactEdges[0];
			collision.FirstPart = edge.GetStartPoint(edge.GetCompactLedge()).GetClientData();
			edge = situation.CompactEdges[1];
			collision.SecondPart = edge.GetStartPoint(edge.GetCompactLedge()).GetClientData();
			collision.Position = PhysicsMath.ToVector(situation.ContactPointWorldSpace);
			collision.Normal = PhysicsMath.ToVector(situation.SurfaceNormal);
			collision.Speed = PhysicsMath.ToVector(situation.Speed);
		}
		_user.Collided(in collision);
	}

	bool ICollisionFilter.CheckObjectsForCollisionDetection(RealObject firstObject, RealObject secondObject)
	{
		bool groupsCollide = _groupFilter.CheckObjectsForCollisionDetection(firstObject, secondObject);
		if (groupsCollide)
		{
			return _user.CanCollide(firstObject.ClientData, secondObject.ClientData);
		}
		return groupsCollide;
	}

	void ICollisionFilter.EnvironmentWillBeDeleted()
	{
		_environment = null;
	}

	public static PhysicsWorld Create(PhysicsWorldParameters parameters, IPhysicsWorldUser user)
	{
		if (s_material == null)
		{
			s_material = new SimpleMaterial((float)parameters.Friction, (float)parameters.Elasticity);
		}

		PhysicsWorld world = new(user, parameters.MinTimeBetweenCollisions);
		ApplicationEnvironment applicationEnvironment = new();
		applicationEnvironment.CollisionFilter = world;
		PhysicsEnvironment environment = EnvironmentManager.GetEnvironmentManager().CreateEnvironment(applicationEnvironment);
		world._environment = environment;
		MinDistanceSettings.Instance.MaxSpawnedMinDistanceCount = parameters.MaxSpawnedMinDistances;
		environment.SetDeltaPsiTime(1.0f / parameters.SimulationRate);

		RangeManager rangeManager = environment.GetRangeManager();
		rangeManager.LookAheadTimeWorld = parameters.LookAheadWorld[0];
		rangeManager.LookAheadRadiusFactorWorld = parameters.LookAheadWorld[1];
		rangeManager.LookAheadMinDistanceWorld = parameters.LookAheadWorld[2];
		rangeManager.LookAheadMaxDistanceWorld = parameters.LookAheadWorld[3];
		rangeManager.LookAheadMinSecondsWorld = parameters.LookAheadWorld[4];
		rangeManager.LookAheadTimeIntra = parameters.LookAheadIntra[0];
		rangeManager.LookAheadRadiusFactorIntra = parameters.LookAheadIntra[1];
		rangeManager.LookAheadMinDistanceIntra = parameters.LookAheadIntra[2];
		rangeManager.LookAheadMaxDistanceIntra = parameters.LookAheadIntra[3];
		rangeManager.LookAheadMinSecondsIntra = parameters.LookAheadIntra[4];

		FloatPoint gravity = new FloatPoint(0.0f, 0.0f, 0.0f);
		environment.SetGravity(ref gravity);
		environment.AddGlobalObjectListener(world);
		environment.AddGlobalCollisionListener(world);

		AnomalyLimits limits = environment.GetAnomalyLimits();
		limits.MaxVelocity = parameters.MaxVelocity;
		limits.MaxAngularVelocityPerPsi = parameters.MaxAngularVelocityPerPsi;

		s_worldCount++;
		return world;
	}

	public void Destroy()
	{
		Environment.Delete();
		if (--s_worldCount == 0)
		{
			s_material = null;
			PointSoupSurfaceBuilder.Cleanup();
		}
	}

	public void Simulate(float deltaTime)
	{
		Environment.SimulateVariableTimeStep(deltaTime);
	}

	public double Time => Environment.GetCurrentTime().GetTime();

	public int RayHits(in Vector start, in Vector direction, float length, Span<PhysicsRayHit> hits)
	{
		RaySolverTemplate rayTemplate = new();
		SetupRay(rayTemplate, start, direction, length);
		RaySolverMinHash solver = new(rayTemplate);
		solver.CheckRayAgainstAllObjectsInSimulation(Environment);
		return CollectRayHits(solver.GetResultMinHash(), hits);
	}

	public bool BeamHit(in Vector start, in Vector direction, float length, string group, out PhysicsBeamHit hit)
	{
		hit = default;

		RaySolverTemplate rayTemplate = new();
		SetupRay(rayTemplate, start, direction, length);
		RaySolverMinHash solver = new(rayTemplate);
		solver.CheckRayAgainstAllObjectsInSimulation(Environment);
		MinHash hits = solver.GetResultMinHash();
		if (hits.ElementCount <= 0)
		{
			return false;
		}

		RayHit? rayHit;
		while ((rayHit = (RayHit?)hits.FindMinElement()) != null)
		{
			RealObject hitObject = rayHit.HitRealObject;
			if ((hitObject.NoCollisionGroupIdentifier.Length == 0 || group.Length == 0 || hitObject.NoCollisionGroupIdentifier != group)
				&& hitObject.ClientData != null)
			{
				float distance = hits.FindMinValue();
				hit.User = hitObject.ClientData;
				hit.Part = rayHit.HitCompactLedge != null ? (uint)rayHit.HitCompactLedge.GetClientData() : 0;
				hit.Distance = distance;

				FloatPoint normal = default;
				ObjectCache cache = hitObject.GetCacheObject();
				cache.TransformVectorToWorldCoords(in rayHit.HitSurfaceDirectionObjectSpace, ref normal);
				cache.RemoveReference();
				hit.NormalWorldSpace = PhysicsMath.ToVector(normal);

				FloatPoint point = default;
				point.Set(start.X + direction.X * distance, start.Y + direction.Y * distance, start.Z + direction.Z * distance);
				FloatPoint speed = default;
				hitObject.GetCore().GetSurfaceSpeedWorld(in point, ref speed);
				hit.SurfaceSpeedWorldSpace = PhysicsMath.ToVector(speed);
				return true;
			}
			hits.RemoveMin();
		}
		return false;
	}

	public int GetObjectsInSphere(in Vector center, float radius, Span<IPhysicsObjectUser?> users)
	{
		SphereSolverTemplate sphereTemplate = default;
		PhysicsMath.ToPhysics(ref sphereTemplate.Center, center);
		sphereTemplate.Radius = radius;
		sphereTemplate.MaxTraversalDepth = 4;
		SphereSolver solver = new();
		solver.CheckSphereAgainstEnvironment(in sphereTemplate, Environment);
		int count = 0;
		for (int objectIndex = 0; objectIndex < solver.IntrudingObjects.Count() && count < users.Length; objectIndex++)
		{
			IPhysicsObjectUser? user = solver.IntrudingObjects.ElementAt(objectIndex).ClientData;
			if (user != null)
			{
				users[count++] = user;
			}
		}
		return count;
	}

	internal Ball CreateBall(float radius, RealObjectTemplate objectTemplate, in Vector position, in Quaternion orientation)
	{
		FloatPoint physicsPosition = default;
		PhysicsMath.ToPhysics(ref physicsPosition, position);
		FloatQuaternion rotation = default;
		PhysicsMath.ToPhysics(ref rotation, orientation);
		if (objectTemplate.DefaultMaterial == null)
		{
			objectTemplate.DefaultMaterial = s_material;
		}
		BallTemplate ballTemplate = new();
		ballTemplate.Radius = radius;
		return Environment.CreateBall(ballTemplate, objectTemplate, in rotation, in physicsPosition);
	}

	internal Polygon CreatePolygon(SurfaceManager surfaceManager, RealObjectTemplate objectTemplate, in Vector position,
		in Quaternion orientation)
	{
		FloatPoint physicsPosition = default;
		PhysicsMath.ToPhysics(ref physicsPosition, position);
		FloatQuaternion rotation = default;
		PhysicsMath.ToPhysics(ref rotation, orientation);
		if (objectTemplate.DefaultMaterial == null)
		{
			objectTemplate.DefaultMaterial = s_material;
		}
		return Environment.CreatePolygon(surfaceManager, objectTemplate, in rotation, in physicsPosition);
	}

	internal static void SetupRay(RaySolverTemplate rayTemplate, in Vector start, in Vector direction, float length)
	{
		rayTemplate.RayLength = length;
		PhysicsMath.ToPhysics(ref rayTemplate.RayStartPoint, start);
		rayTemplate.RayNormalizedDirection.Set(direction.X, direction.Y, direction.Z);
	}

	internal static int CollectRayHits(MinHash resultHash, Span<PhysicsRayHit> hits)
	{
		int count = 0;
		RayHit? hit;
		while ((hit = (RayHit?)resultHash.FindMinElement()) != null && count < hits.Length)
		{
			IPhysicsObjectUser? user = hit.HitRealObject.ClientData;
			if (user != null)
			{
				ref PhysicsRayHit output = ref hits[count++];
				output = default;
				output.User = user;
				output.Distance = hit.HitDistance;
				output.NormalObjectSpace = PhysicsMath.ToVector(hit.HitSurfaceDirectionObjectSpace);
				output.Part = hit.HitCompactLedge != null ? (uint)hit.HitCompactLedge.GetClientData() : 0;
			}
			resultHash.Remove(hit);
		}
		return count;
	}
}
