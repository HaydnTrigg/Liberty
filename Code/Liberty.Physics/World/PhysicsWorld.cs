using System;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.World;

public sealed class PhysicsWorld : IDisposable
{
	internal static Material? s_material;

	private static int s_worldCount;

	internal PhysicsEnvironment? _environment;
	private PhysicsEnvironment Environment => _environment ?? throw new InvalidOperationException("The world was destroyed.");
	private readonly IPhysicsWorldUser _user;
	private readonly double _minTimeBetweenCollisions;
	private readonly CollisionGroupFilter _groupFilter = new();
	internal static readonly RayHit[] s_rayHits = new RayHit[RaySolver.MaxRayHits];
	private static readonly RaySolverMinHash s_raySolver = new(s_rayHits);

	private PhysicsWorld(IPhysicsWorldUser user, double minTimeBetweenCollisions)
	{
		_user = user;
		_minTimeBetweenCollisions = minTimeBetweenCollisions;
	}

	internal static int RandomSeed
	{
		get => PhysicsRandom.GetSeed();
		set => PhysicsRandom.SetSeed(value);
	}

	internal void ObjectChanged(RealObject realObject, PhysicsObjectEvent objectEvent) => _user.ObjectChanged(realObject.ClientData, objectEvent);

	internal void Collided(ContactSituation situation, float timeSinceLastCollision)
	{
		if (timeSinceLastCollision <= _minTimeBetweenCollisions)
		{
			return;
		}

		PhysicsCollision collision = default;
		collision.FirstUser = situation.Objects[0].ClientData;
		collision.SecondUser = situation.Objects[1].ClientData;
		if (collision.FirstUser != null && collision.SecondUser != null)
		{
			CompactEdge edge = situation.CompactEdges[0];
			collision.FirstPart = edge.GetStartPoint(edge.CompactLedge).GetClientData();
			edge = situation.CompactEdges[1];
			collision.SecondPart = edge.GetStartPoint(edge.CompactLedge).GetClientData();
			collision.Position = situation.ContactPointWorldSpace;
			collision.Normal = situation.SurfaceNormal;
			collision.Speed = situation.Speed;
		}
		_user.Collided(in collision);
	}

	internal bool CheckObjectsForCollisionDetection(RealObject firstObject, RealObject secondObject)
	{
		bool groupsCollide = _groupFilter.CheckObjectsForCollisionDetection(firstObject, secondObject);
		if (groupsCollide)
		{
			return _user.CanCollide(firstObject.ClientData, secondObject.ClientData);
		}
		return groupsCollide;
	}

	internal void EnvironmentWillBeDeleted() => _environment = null;

	public static PhysicsWorld Create(PhysicsWorldParameters parameters, IPhysicsWorldUser user)
	{
		if (s_material == null)
		{
			s_material = new Material((float)parameters.Friction, (float)parameters.Elasticity);
		}

		PhysicsWorld world = new(user, parameters.MinTimeBetweenCollisions);
		PhysicsEnvironment environment = new(world);
		world._environment = environment;
		MinDistanceSettings.Instance.MaxSpawnedMinDistanceCount = parameters.MaxSpawnedMinDistances;
		environment.DeltaPsiTime = 1.0f / parameters.SimulationRate;

		RangeManager rangeManager = environment.RangeManager;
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

		environment.AnomalyManager.MaxVelocity = parameters.MaxVelocity;
		environment.AnomalyManager.MaxAngularVelocityPerPsi = parameters.MaxAngularVelocityPerPsi;

		s_worldCount++;
		return world;
	}

	public void Dispose()
	{
		Environment.Delete();
		if (--s_worldCount == 0)
		{
			s_material = null;
		}
	}

	public void Simulate(float deltaTime) => Environment.TimeManager.SimulateVariableTimeStep(Environment, deltaTime);

	internal double Time => Environment.CurrentTime.Time;

	public int RayHits(in Vector start, in Vector direction, float length, Span<PhysicsRayHit> hits)
	{
		RaySolverMinHash solver = StartRay(start, direction, length);
		solver.CheckRayAgainstAllObjectsInSimulation(Environment);
		return CollectRayHits(solver.ResultMinHash, hits);
	}

	public bool BeamHit(in Vector start, in Vector direction, float length, string group, out PhysicsBeamHit hit)
	{
		hit = default;

		RaySolverMinHash solver = StartRay(start, direction, length);
		solver.CheckRayAgainstAllObjectsInSimulation(Environment);
		MinHash hits = solver.ResultMinHash;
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
				hit.Part = rayHit.HitCompactLedge != null ? (uint)rayHit.HitCompactLedge.ClientData : 0;
				hit.Distance = distance;

				FloatPoint normal = default;
				ObjectCache cache = hitObject.GetCacheObject();
				cache.TransformVectorToWorldCoords(in rayHit.HitSurfaceDirectionObjectSpace, ref normal);
				cache.RemoveReference();
				hit.NormalWorldSpace = normal;

				FloatPoint point = default;
				point.Set(start.X + direction.X * distance, start.Y + direction.Y * distance, start.Z + direction.Z * distance);
				FloatPoint speed = default;
				hitObject.PhysicalCore.GetSurfaceSpeedWorld(in point, ref speed);
				hit.SurfaceSpeedWorldSpace = speed;
				return true;
			}
			hits.RemoveMin();
		}
		return false;
	}

	public int GetObjectsInSphere(in Vector center, float radius, Span<IPhysicsObjectUser?> users)
	{
		SphereSolver solver = new();
		solver.CheckSphereAgainstEnvironment(center, radius, 4, Environment);
		int count = 0;
		for (int objectIndex = 0; objectIndex < solver.IntrudingObjects.Count && count < users.Length; objectIndex++)
		{
			IPhysicsObjectUser? user = solver.IntrudingObjects[objectIndex].ClientData;
			if (user != null)
			{
				users[count++] = user;
			}
		}
		return count;
	}

	internal Ball CreateBall(float radius, RealObjectTemplate objectTemplate, in Vector position, in Quaternion orientation)
	{
		FloatPoint physicsPosition = position;
		FloatQuaternion rotation = orientation;
		return Environment.CreateBall(radius, objectTemplate, in rotation, in physicsPosition);
	}

	internal Polygon CreatePolygon(SurfaceManager surfaceManager, RealObjectTemplate objectTemplate, in Vector position,
		in Quaternion orientation)
	{
		FloatPoint physicsPosition = position;
		FloatQuaternion rotation = orientation;
		return Environment.CreatePolygon(surfaceManager, objectTemplate, in rotation, in physicsPosition);
	}

	internal static RaySolverMinHash StartRay(in Vector start, in Vector direction, float length)
	{
		s_raySolver.Reset(start, direction, length);
		return s_raySolver;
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
				output.NormalObjectSpace = hit.HitSurfaceDirectionObjectSpace;
				output.Part = hit.HitCompactLedge != null ? (uint)hit.HitCompactLedge.ClientData : 0;
			}
			resultHash.Remove(hit);
		}
		return count;
	}
}
