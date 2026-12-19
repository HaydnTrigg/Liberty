using System.Diagnostics;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.World;

public sealed class PhysicsBody : IDisposable
{
	internal readonly RealObject _realObject;

	private PhysicsBody(RealObject realObject) => _realObject = realObject;

	public static PhysicsBody CreatePolygon(PhysicsWorld world, PhysicsShape shape, in PhysicsBodyParameters parameters, in Vector position,
		in Quaternion orientation, IPhysicsObjectUser? user)
	{
		RealObjectTemplate objectTemplate = new(parameters);
		if (parameters.MassCenterAtOrigin)
		{
			TransformMatrix massCenter = default;
			massCenter.SetIdentity();
			objectTemplate.MassCenterOverride = massCenter;
		}

		Polygon polygon = world.CreatePolygon(shape._surfaceManager, objectTemplate, position, orientation);
		polygon.ClientData = user;
		return new PhysicsBody(polygon);
	}

	public static PhysicsBody CreateBall(PhysicsWorld world, float radius, in PhysicsBodyParameters parameters, in Vector position,
		in Quaternion orientation, IPhysicsObjectUser? user)
	{
		Ball ball = world.CreateBall(radius, new RealObjectTemplate(parameters), position, orientation);
		ball.ClientData = user;
		return new PhysicsBody(ball);
	}

	public void Dispose() => _realObject.DeleteSilently();

	public PhysicsGolem AddGolem(in PhysicsGolemParameters parameters, IPhysicsGolemUser? user) => new(this, parameters, user);

	public void GetTransform(out Vector position, out Quaternion orientation)
	{
		FloatQuaternion rotation = default;
		FloatPoint point = default;
		_realObject.GetWorldFromObjectRotationAt(ref rotation, ref point);
		position = point;
		orientation = rotation;
	}

	public void Beam(in Vector position, in Quaternion orientation, bool optimize)
	{
		FloatPoint point = position;
		FloatQuaternion rotation = orientation;
		_realObject.BeamObjectToNewPosition(in rotation, in point, optimize);
	}

	public float Mass
	{
		get => _realObject.PhysicalCore.Mass;
		internal set
		{
			FloatPoint inertia = _realObject.PhysicalCore.RotationInertia;
			inertia.HesseValue = value;
			_realObject.ChangeMass(value);
			_realObject.PhysicalCore.SetRotationInertia(in inertia);
		}
	}

	public Vector Inertia
	{
		get => _realObject.PhysicalCore.RotationInertia;
		internal set
		{
			FloatPoint inertiaWithMass = value;
			inertiaWithMass.HesseValue = _realObject.PhysicalCore.Mass;
			_realObject.PhysicalCore.SetRotationInertia(in inertiaWithMass);
		}
	}

	public void GetDamping(out float linear, out Vector angular)
	{
		Core core = _realObject.PhysicalCore;
		linear = core.SpeedDampFactor;
		angular = core.RotationSpeedDampFactor;
	}

	public void SetDamping(float linear, in Vector angular)
	{
		Core core = _realObject.PhysicalCore;
		core.SpeedDampFactor = linear;
		FloatPoint angularDamping = angular;
		core.RotationSpeedDampFactor = angularDamping;
	}

	public string Group
	{
		get => _realObject.NoCollisionGroupIdentifier;
		set
		{
			int groupLength = value.IndexOf('\0');
			if (groupLength < 0) groupLength = value.Length;
			_realObject.NoCollisionGroupIdentifier = value[..Math.Min(groupLength, RealObject.NoCollisionGroupStringLength - 1)];
			_realObject.RecheckCollisionFilter();
		}
	}

	public float GeometryRadius() => _realObject.GetGeometricRadius();

	public bool OwnRadius(PhysicsShape? shape, out float radius)
	{
		RealObject realObject = _realObject;
		radius = 0.0f;
		if (realObject.ControllerPhantom != null)
		{
			return false;
		}

		float geometryRadius = 0.0f;
		float radiusDeviation = 0.0f;
		switch (realObject.Type)
		{
		case ObjectType.Polygon:
		{
			FloatPoint center = default;
			Debug.Assert(shape != null);
			shape._surfaceManager.GetMassCenter(ref center);
			shape._surfaceManager.GetRadiusAndRadiusDeviationToGivenCenter(in center, ref geometryRadius, ref radiusDeviation);
			break;
		}

		case ObjectType.Ball:
			geometryRadius = realObject.ShiftCoreFromObject.Length();
			break;

		default:
			throw new UnreachableException();
		}

		radius = geometryRadius + realObject.ExtraRadius;
		return true;
	}

	public int RayHits(in Vector start, in Vector direction, float length, Span<PhysicsRayHit> hits)
	{
		RaySolverMinHash solver = PhysicsWorld.StartRay(start, direction, length);
		solver.CheckRayAgainstObject(_realObject);
		return PhysicsWorld.CollectRayHits(solver.ResultMinHash, hits);
	}

	public Vector CenterOfMass(PhysicsShape? shape)
	{
		TransformMatrix worldFromObject = default;
		_realObject.GetWorldFromObjectAt(ref worldFromObject);

		FloatPoint centerWorldSpace = default;
		if (shape != null)
		{
			FloatPoint centerObjectSpace = default;
			shape._surfaceManager.GetMassCenter(ref centerObjectSpace);
			worldFromObject.TransformPoint(in centerObjectSpace, ref centerWorldSpace);
		}
		else
		{
			centerWorldSpace.Set(in worldFromObject.Translation);
		}
		return centerWorldSpace;
	}

	public Vector Velocity => _realObject.PhysicalCore.Speed;

	public Vector RotationSpeedCoreSpace => _realObject.PhysicalCore.RotationSpeed;

	public void AddCoreVelocity(in Vector velocity)
	{
		ref FloatPoint speed = ref _realObject.PhysicalCore.Speed;
		speed.Coordinates[0] += velocity.X;
		speed.Coordinates[1] += velocity.Y;
		speed.Coordinates[2] += velocity.Z;
	}

	public void AddVelocity(in Vector velocity)
	{
		FloatPoint velocityWorldSpace = velocity;
		_realObject.AsyncAddSpeedObjectWorld(in velocityWorldSpace);
	}

	public void AddRotationSpeedCoreSpace(in Vector speed)
	{
		FloatPoint rotationSpeedCoreSpace = speed;
		_realObject.AsyncAddRotationSpeedObjectCore(in rotationSpeedCoreSpace);
	}

	public void PushAtPoint(in Vector impulse, in Vector point)
	{
		FloatPoint impulseWorldSpace = impulse;
		FloatPoint pointWorldSpace = point;
		_realObject.AsyncPushObjectWorld(in pointWorldSpace, in impulseWorldSpace);
	}

	public void CenterPush(in Vector impulse, float factor)
	{
		FloatPoint impulseWorldSpace = impulse;
		_realObject.PhysicalCore.AsyncCenterPushCoreMultipleWorld(in impulseWorldSpace, factor);
	}

	internal void RotationPush(in Vector impulse, float factor, bool coreSpace)
	{
		FloatPoint rotationImpulse = impulse;
		if (coreSpace)
		{
			_realObject.PhysicalCore.AsyncRotationPushCoreMultipleCore(in rotationImpulse, factor);
		}
		else
		{
			_realObject.PhysicalCore.AsyncRotationPushCoreMultipleWorld(in rotationImpulse, factor);
		}
	}

	public void EnsureInSimulation() => _realObject.EnsureInSimulation();

	public void DisableSimulation() => _realObject.DisableSimulation();

	public void Attach(PhysicsBody child, float distance, bool copyGroup)
	{
		if (copyGroup)
		{
			child._realObject.NoCollisionGroupIdentifier = _realObject.NoCollisionGroupIdentifier;
		}
		ObjectAttacher.AttachObject(_realObject, child._realObject, distance);
	}

	public void Detach(in PhysicsBodyParameters parameters)
	{
		RealObject realObject = _realObject;
		RealObjectTemplate objectTemplate = new(parameters);
		if (realObject.Type == ObjectType.Ball)
		{
			objectTemplate.ExtraRadius = realObject.ExtraRadius;
		}
		ObjectAttacher.DetachObject(realObject, objectTemplate);
	}

	public void RepositionAttached(in Vector position, in Quaternion orientation)
	{
		FloatPoint point = position;
		FloatQuaternion rotation = orientation;
		ObjectAttacher.RepositionObjectInParentSpace(null, _realObject, in rotation, in point);
	}

	internal PhysicsBodyState DebugState()
	{
		Core core = _realObject.PhysicalCore;
		PhysicsBodyState state = default;
		state.Position = core.PositionWorldFromCoreLastPsi;
		state.Speed = core.Speed;
		state.RotationSpeedCoreSpace = core.RotationSpeed;
		state.Orientation = core.RotationWorldFromCoreLastPsi;
		state.Moving = core.MovementState.IsSimulated();
		return state;
	}
}
