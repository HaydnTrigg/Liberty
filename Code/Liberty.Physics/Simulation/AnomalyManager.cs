using System.Diagnostics;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal sealed class AnomalyManager
{
	public float MaxVelocity = 2000.0f;
	public float MaxAngularVelocityPerPsi = (float)(MathConstants.Pi * 0.5f);

	public void MaxVelocityExceeded(ref FloatPoint velocityInOut)
	{
		float squareSpeed = velocityInOut.SquaredLength();
		velocityInOut.Multiply(0.99f * MaxVelocity / MathF.Sqrt(squareSpeed));
	}

	public void MaxAngularVelocityExceeded(Core core, ref FloatPoint angularVelocityInOut)
	{
		float squareRotationSpeed = angularVelocityInOut.SquaredLength();
		float maxRotationSpeed = MaxAngularVelocityPerPsi * core.Environment.InverseDeltaPsiTime;
		angularVelocityInOut.Multiply(0.9f * maxRotationSpeed / MathF.Sqrt(squareRotationSpeed));
	}

	private static void SolveInterPenetrationSimple(RealObject firstObject, RealObject secondObject)
	{
		PhysicsEnvironment environment = firstObject.Environment;
		float deltaTime = environment.DeltaPsiTime;
		Core firstCore = firstObject.PhysicalCore;
		Core secondCore = secondObject.PhysicalCore;

		ref readonly TransformMatrix firstWorldFromCore = ref firstCore.WorldFromCoreLastPsi;
		ref readonly TransformMatrix secondWorldFromCore = ref secondCore.WorldFromCoreLastPsi;

		FloatPoint firstToSecondDirection = secondWorldFromCore.Translation - firstWorldFromCore.Translation;
		if (firstToSecondDirection.GetLengthAndNormalize() < 0.01f)
		{
			firstToSecondDirection.Set(1.0f, 0.0f, 0.0f);
		}

		float speedChange = GetPushSpeedPenetration(firstObject);

		if (firstCore.MovementState.IsSimulated())
		{
			FloatPoint firstImpulse = firstToSecondDirection * (-speedChange * firstCore.Mass);
			firstObject.AsyncPushObjectWorld(in firstWorldFromCore.Translation, in firstImpulse);
			FloatPoint rotationSpeed = new FloatPoint(deltaTime, 0, 0);
			firstObject.AsyncAddRotationSpeedObjectCore(in rotationSpeed);
		}

		if (secondCore.MovementState.IsSimulated())
		{
			FloatPoint secondImpulse = firstToSecondDirection * (speedChange * secondCore.Mass);
			secondObject.AsyncPushObjectWorld(in firstWorldFromCore.Translation, in secondImpulse);
			FloatPoint rotationSpeed = new FloatPoint(deltaTime, 0, 0);
			secondObject.AsyncAddRotationSpeedObjectCore(in rotationSpeed);
		}
	}

	public void InterPenetration(MinDistance minDistance, RealObject firstObject, RealObject secondObject)
	{
		Span<RealObject> objects = new RealObject[2];
		objects[0] = firstObject;
		objects[1] = secondObject;
		int unmovableIndex = 0;

		if (secondObject.PhysicalCore.PhysicallyUnmovable)
		{
			unmovableIndex = 1;
		}

		if (!objects[unmovableIndex].PhysicalCore.PhysicallyUnmovable)
		{
			SolveInterPenetrationSimple(firstObject, secondObject);
			return;
		}

		if (minDistance.Synapses[unmovableIndex].Status > SynapsePolygonStatus.Triangle)
		{
			SolveInterPenetrationSimple(firstObject, secondObject);
			return;
		}

		RealObject movingObject = objects[1 - unmovableIndex];
		FloatPoint movingPositionWorldSpace = default;
		ref readonly TransformMatrix movingWorldFromCore = ref movingObject.PhysicalCore.WorldFromCoreLastPsi;
		movingPositionWorldSpace.Set(in movingWorldFromCore.Translation);

		ObjectCache unmovableCache = objects[unmovableIndex].GetCacheObjectNoLock();
		FloatPoint movingPositionObjectSpace = default;
		unmovableCache.WorldFromObject.InverseTransformPoint(in movingPositionWorldSpace, ref movingPositionObjectSpace);

		CompactLedge unmovableLedge = minDistance.Synapses[unmovableIndex].Ledge;
		FloatPoint pushDirection = default;
		pushDirection.Set(1.0f, 0.0f, 0.0f);
		float biggestDistance = -NumericLimits.DoubleMax;

		for (int triangleIndex = 0; triangleIndex < unmovableLedge.TriangleCount; triangleIndex++)
		{
			CompactTriangle ledgeTriangle = unmovableLedge.GetTriangle(triangleIndex);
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
		}

		FloatPoint worldPushDirection = default;
		unmovableCache.WorldFromObject.TransformVector(in pushDirection, ref worldPushDirection);

		FloatPoint worldPushVelocity = default;
		worldPushVelocity.Set(in worldPushDirection);

		float speedChange = GetPushSpeedPenetration(firstObject);

		Core movingCore = movingObject.PhysicalCore;
		if (movingCore.MovementState.IsSimulated())
		{
			worldPushVelocity.Multiply(speedChange);
			movingObject.AsyncAddSpeedObjectWorld(in worldPushVelocity);
		}
	}

	private static float GetPushSpeedPenetration(RealObject realObject)
	{
		float deltaTime = realObject.Environment.DeltaPsiTime;
		float gravity = realObject.Environment.Gravity.Length();
		float speedChange = (gravity * 2.0f) * deltaTime;
		return speedChange;
	}
}
