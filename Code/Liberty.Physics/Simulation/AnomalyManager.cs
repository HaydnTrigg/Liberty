using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class AnomalyManager
{
	public AnomalyManager()
	{
	}

	public virtual void EnvironmentWillBeDeleted()
	{
	}

	public virtual void MaxVelocityExceeded(AnomalyLimits limits, ref FloatPoint velocityInOut)
	{
		float squareSpeed = velocityInOut.SquaredLength();
		float maxSpeed = limits.GetMaxVelocity();
		velocityInOut.Multiply(0.99f * maxSpeed / MathF.Sqrt(squareSpeed));
	}

	public virtual void MaxAngularVelocityExceeded(AnomalyLimits limits, Core core, ref FloatPoint angularVelocityInOut)
	{
		float squareRotationSpeed = angularVelocityInOut.SquaredLength();
		float maxRotationSpeed = limits.GetMaxAngularVelocityPerPsi() * core.Environment.GetInverseDeltaPsiTime();
		angularVelocityInOut.Multiply(0.9f * maxRotationSpeed / MathF.Sqrt(squareRotationSpeed));
	}

	public void SolveInterPenetrationSimple(RealObject firstObject, RealObject secondObject)
	{
		PhysicsEnvironment environment = firstObject.GetEnvironment();
		float deltaTime = environment.GetDeltaPsiTime();
		Core firstCore = firstObject.GetCore();
		Core secondCore = secondObject.GetCore();

		ref readonly TransformMatrix firstWorldFromCore = ref firstCore.GetWorldFromCorePsi();
		ref readonly TransformMatrix secondWorldFromCore = ref secondCore.GetWorldFromCorePsi();

		FloatPoint firstToSecondDirection = default;
		firstToSecondDirection.Subtract(in secondWorldFromCore.Translation, in firstWorldFromCore.Translation);
		if (firstToSecondDirection.GetLengthAndNormalize() < 0.01f)
		{
			firstToSecondDirection.Set(1.0f, 0.0f, 0.0f);
		}

		float speedChange = GetPushSpeedPenetration(firstObject);

		if (firstCore.MovementState.IsSimulated())
		{
			FloatPoint firstImpulse = default;
			firstImpulse.SetMultiple(in firstToSecondDirection, -speedChange * firstCore.GetMass());
			firstObject.AsyncPushObjectWorld(in firstWorldFromCore.Translation, in firstImpulse);
			FloatPoint rotationSpeed = new FloatPoint(deltaTime, 0, 0);
			firstObject.AsyncAddRotationSpeedObjectCore(in rotationSpeed);
		}

		if (secondCore.MovementState.IsSimulated())
		{
			FloatPoint secondImpulse = default;
			secondImpulse.SetMultiple(in firstToSecondDirection, speedChange * secondCore.GetMass());
			secondObject.AsyncPushObjectWorld(in firstWorldFromCore.Translation, in secondImpulse);
			FloatPoint rotationSpeed = new FloatPoint(deltaTime, 0, 0);
			secondObject.AsyncAddRotationSpeedObjectCore(in rotationSpeed);
		}
	}

	public virtual void InterPenetration(MinDistance minDistance, RealObject firstObject, RealObject secondObject)
	{
		Span<RealObject> objects = new RealObject[2];
		objects[0] = firstObject;
		objects[1] = secondObject;
		int unmovableIndex = 0;

		if (secondObject.GetCore().PhysicallyUnmovable)
		{
			unmovableIndex = 1;
		}

		if (!objects[unmovableIndex].GetCore().PhysicallyUnmovable)
		{
			SolveInterPenetrationSimple(firstObject, secondObject);
			return;
		}

		if (minDistance.Synapses[unmovableIndex].GetStatus() > SynapsePolygonStatus.Triangle)
		{
			SolveInterPenetrationSimple(firstObject, secondObject);
			return;
		}

		RealObject movingObject = objects[1 - unmovableIndex];
		FloatPoint movingPositionWorldSpace = default;
		ref readonly TransformMatrix movingWorldFromCore = ref movingObject.GetCore().GetWorldFromCorePsi();
		movingPositionWorldSpace.Set(in movingWorldFromCore.Translation);

		ObjectCache unmovableCache = objects[unmovableIndex].GetCacheObjectNoLock();
		FloatPoint movingPositionObjectSpace = default;
		unmovableCache.WorldFromObject.InverseTransformPoint(in movingPositionWorldSpace, ref movingPositionObjectSpace);

		CompactLedge unmovableLedge = minDistance.Synapses[unmovableIndex].GetLedge();
		CompactTriangle ledgeTriangle = unmovableLedge.GetFirstTriangle();

		FloatPoint pushDirection = default;
		pushDirection.Set(1.0f, 0.0f, 0.0f);
		float biggestDistance = -NumericLimits.DoubleMax;

		for (int triangleIndex = 0; triangleIndex < unmovableLedge.GetTriangleCount(); triangleIndex++)
		{
			FixedArray3<FloatPoint> trianglePoints = default;
			trianglePoints[0].Set(in ledgeTriangle.GetEdge(0).GetStartPoint(unmovableLedge));
			trianglePoints[1].Set(in ledgeTriangle.GetEdge(1).GetStartPoint(unmovableLedge));
			trianglePoints[2].Set(in ledgeTriangle.GetEdge(2).GetStartPoint(unmovableLedge));

			FloatPoint hessePlane = default;
			hessePlane.CalculateHesse(in trianglePoints[0], in trianglePoints[2], in trianglePoints[1]);
			hessePlane.NormalizeHesse();

			float distance = hessePlane.GetDistance(in movingPositionObjectSpace);
			if (distance > biggestDistance)
			{
				biggestDistance = distance;
				pushDirection.Set(in hessePlane);
			}

			ledgeTriangle = ledgeTriangle.GetNextTriangle();
		}

		FloatPoint worldPushDirection = default;
		unmovableCache.WorldFromObject.TransformVector(in pushDirection, ref worldPushDirection);

		FloatPoint worldPushVelocity = default;
		worldPushVelocity.Set(in worldPushDirection);

		float speedChange = GetPushSpeedPenetration(firstObject);

		Core movingCore = movingObject.GetCore();
		if (movingCore.MovementState.IsSimulated())
		{
			worldPushVelocity.Multiply(speedChange);
			movingObject.AsyncAddSpeedObjectWorld(in worldPushVelocity);
		}
	}

	public virtual float GetPushSpeedPenetration(RealObject realObject)
	{
		float deltaTime = realObject.GetEnvironment().GetDeltaPsiTime();
		float gravity = realObject.GetEnvironment().GetGravity().Length();
		float speedChange = (gravity * 2.0f) * deltaTime;
		return speedChange;
	}

	public virtual bool MaxCollisionsExceededCheckFreezing()
	{
		return true;
	}
}
