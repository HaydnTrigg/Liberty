using System.Diagnostics;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.World;

public sealed class PhysicsBody
{
	internal readonly RealObject _realObject;

	private PhysicsBody(RealObject realObject)
	{
		_realObject = realObject;
	}

	private static void SetupTemplate(RealObjectTemplate objectTemplate, in PhysicsBodyParameters parameters)
	{
		if (!string.IsNullOrEmpty(parameters.Group))
		{
			objectTemplate.SetNoCollisionGroupIdentifier(parameters.Group);
		}
		objectTemplate.Mass = parameters.Mass;
		objectTemplate.SpeedDampFactor = parameters.LinearDamping;
		objectTemplate.RotationSpeedDampFactor = new FloatPoint(parameters.AngularDamping.X, parameters.AngularDamping.Y, parameters.AngularDamping.Z);
		objectTemplate.PhysicallyUnmovable = parameters.Unmovable;
		if (parameters.HasInertia)
		{
			objectTemplate.RotationInertiaIsFactor = false;
			objectTemplate.RotationInertia.Set(parameters.Inertia.X, parameters.Inertia.Y, parameters.Inertia.Z);
			objectTemplate.AutoCheckRotationInertia = 0.0f;
		}
	}

	public static PhysicsBody CreatePolygon(PhysicsWorld world, PhysicsShape shape, in PhysicsBodyParameters parameters, in Vector position,
		in Quaternion orientation, IPhysicsObjectUser? user)
	{
		RealObjectTemplate objectTemplate = new();
		SetupTemplate(objectTemplate, parameters);
		TransformMatrix massCenter = default;
		if (parameters.MassCenterAtOrigin)
		{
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
		RealObjectTemplate objectTemplate = new();
		SetupTemplate(objectTemplate, parameters);
		Ball ball = world.CreateBall(radius, objectTemplate, position, orientation);
		ball.ClientData = user;
		return new PhysicsBody(ball);
	}

	public void Destroy()
	{
		_realObject.DeleteSilently();
	}

	public void GetTransform(out Vector position, out Quaternion orientation)
	{
		FloatQuaternion rotation = default;
		FloatPoint point = default;
		_realObject.GetWorldFromObjectRotationAt(ref rotation, ref point);
		position = PhysicsMath.ToVector(point);
		orientation = PhysicsMath.ToQuaternion(rotation);
	}

	public void Beam(in Vector position, in Quaternion orientation, bool optimize)
	{
		FloatPoint point = default;
		PhysicsMath.ToPhysics(ref point, position);
		FloatQuaternion rotation = default;
		PhysicsMath.ToPhysics(ref rotation, orientation);
		_realObject.BeamObjectToNewPosition(in rotation, in point, optimize);
	}

	public float GetMass()
	{
		return _realObject.GetCore().GetMass();
	}

	public void SetMass(float mass)
	{
		RealObject realObject = _realObject;
		FloatPoint inertia = realObject.GetCore().GetRotationInertia();
		inertia.HesseValue = mass;
		realObject.ChangeMass(mass);
		realObject.GetCore().SetRotationInertia(in inertia);
	}

	public Vector GetInertia()
	{
		return PhysicsMath.ToVector(_realObject.GetCore().GetRotationInertia());
	}

	public void SetInertia(in Vector inertia)
	{
		FloatPoint inertiaWithMass = default;
		PhysicsMath.ToPhysics(ref inertiaWithMass, inertia);
		inertiaWithMass.HesseValue = _realObject.GetCore().GetMass();
		_realObject.GetCore().SetRotationInertia(in inertiaWithMass);
	}

	public void GetDamping(out float linear, out Vector angular)
	{
		Core core = _realObject.GetCore();
		linear = core.SpeedDampFactor;
		angular = PhysicsMath.ToVector(core.RotationSpeedDampFactor);
	}

	public void SetDamping(float linear, in Vector angular)
	{
		Core core = _realObject.GetCore();
		core.SpeedDampFactor = linear;
		FloatPoint angularDamping = default;
		PhysicsMath.ToPhysics(ref angularDamping, angular);
		core.RotationSpeedDampFactor = angularDamping;
	}

	public string GetGroup()
	{
		return _realObject.NoCollisionGroupIdentifier;
	}

	public void SetGroup(string group)
	{
		RealObject realObject = _realObject;
		int groupLength = group.IndexOf('\0');
		if (groupLength < 0) groupLength = group.Length;
		realObject.NoCollisionGroupIdentifier = group[..Math.Min(groupLength, RealObject.NoCollisionGroupStringLength - 1)];
		realObject.RecheckCollisionFilter();
	}

	public float GeometryRadius()
	{
		return _realObject.GetGeometricRadius();
	}

	public bool OwnRadius(PhysicsShape? shape, out float radius)
	{
		RealObject realObject = _realObject;
		radius = 0.0f;
		if (realObject.GetControllerPhantom() != null)
		{
			return false;
		}

		float geometryRadius = 0.0f;
		float radiusDeviation = 0.0f;
		switch (realObject.GetObjectType())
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
			geometryRadius = realObject.GetShiftCoreFromObject().Length();
			break;

		default:
			throw PhysicsLog.FatalError();
		}

		radius = geometryRadius + realObject.GetExtraRadius();
		return true;
	}

	public int RayHits(in Vector start, in Vector direction, float length, Span<PhysicsRayHit> hits)
	{
		RaySolverTemplate rayTemplate = new();
		PhysicsWorld.SetupRay(rayTemplate, start, direction, length);
		RaySolverMinHash solver = new(rayTemplate);
		solver.CheckRayAgainstObject(_realObject);
		return PhysicsWorld.CollectRayHits(solver.GetResultMinHash(), hits);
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
			centerWorldSpace.Set(in worldFromObject.GetPosition());
		}
		return PhysicsMath.ToVector(centerWorldSpace);
	}

	public Vector GetVelocity()
	{
		return PhysicsMath.ToVector(_realObject.GetCore().Speed);
	}

	public Vector GetRotationSpeedCoreSpace()
	{
		return PhysicsMath.ToVector(_realObject.GetCore().RotationSpeed);
	}

	public void AddCoreVelocity(in Vector velocity)
	{
		ref FloatPoint speed = ref _realObject.PhysicalCore.Speed;
		speed.Coordinates[0] += velocity.X;
		speed.Coordinates[1] += velocity.Y;
		speed.Coordinates[2] += velocity.Z;
	}

	public void AddVelocity(in Vector velocity)
	{
		FloatPoint velocityWorldSpace = default;
		PhysicsMath.ToPhysics(ref velocityWorldSpace, velocity);
		_realObject.AsyncAddSpeedObjectWorld(in velocityWorldSpace);
	}

	public void AddRotationSpeedCoreSpace(in Vector speed)
	{
		FloatPoint rotationSpeedCoreSpace = default;
		PhysicsMath.ToPhysics(ref rotationSpeedCoreSpace, speed);
		_realObject.AsyncAddRotationSpeedObjectCore(in rotationSpeedCoreSpace);
	}

	public void PushAtPoint(in Vector impulse, in Vector point)
	{
		FloatPoint impulseWorldSpace = default;
		PhysicsMath.ToPhysics(ref impulseWorldSpace, impulse);
		FloatPoint pointWorldSpace = default;
		PhysicsMath.ToPhysics(ref pointWorldSpace, point);
		_realObject.AsyncPushObjectWorld(in pointWorldSpace, in impulseWorldSpace);
	}

	public void CenterPush(in Vector impulse, float factor)
	{
		FloatPoint impulseWorldSpace = default;
		PhysicsMath.ToPhysics(ref impulseWorldSpace, impulse);
		_realObject.GetCore().AsyncCenterPushCoreMultipleWorld(in impulseWorldSpace, factor);
	}

	public void RotationPush(in Vector impulse, float factor, bool coreSpace)
	{
		FloatPoint rotationImpulse = default;
		PhysicsMath.ToPhysics(ref rotationImpulse, impulse);
		if (coreSpace)
		{
			_realObject.GetCore().AsyncRotationPushCoreMultipleCore(in rotationImpulse, factor);
		}
		else
		{
			_realObject.GetCore().AsyncRotationPushCoreMultipleWorld(in rotationImpulse, factor);
		}
	}

	public void EnsureInSimulation()
	{
		_realObject.EnsureInSimulation();
	}

	public void DisableSimulation()
	{
		_realObject.DisableSimulation();
	}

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
		RealObjectTemplate objectTemplate = new();
		SetupTemplate(objectTemplate, parameters);
		objectTemplate.PhysicallyUnmovable = false;
		objectTemplate.DefaultMaterial = PhysicsWorld.s_material;
		if (realObject.GetObjectType() == ObjectType.Ball)
		{
			objectTemplate.ExtraRadius = realObject.ExtraRadius;
		}
		ObjectAttacher.DetachObject(realObject, objectTemplate);
	}

	public void RepositionAttached(in Vector position, in Quaternion orientation)
	{
		FloatPoint point = default;
		PhysicsMath.ToPhysics(ref point, position);
		FloatQuaternion rotation = default;
		PhysicsMath.ToPhysics(ref rotation, orientation);
		ObjectAttacher.RepositionObjectInParentSpace(null, _realObject, in rotation, in point);
	}

	public PhysicsBodyState DebugState()
	{
		Core core = _realObject.GetCore();
		PhysicsBodyState state = default;
		state.Position = PhysicsMath.ToVector(core.PositionWorldFromCoreLastPsi);
		state.Speed = PhysicsMath.ToVector(core.Speed);
		state.RotationSpeedCoreSpace = PhysicsMath.ToVector(core.RotationSpeed);
		state.Orientation = PhysicsMath.ToQuaternion(core.RotationWorldFromCoreLastPsi);
		state.Moving = core.MovementState.IsSimulated();
		return state;
	}
}
