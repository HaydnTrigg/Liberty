using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class RangeManager
{
	public PhysicsEnvironment Environment;

	public float LookAheadTimeIntra;

	public float LookAheadRadiusFactorIntra;

	public float LookAheadMinDistanceIntra;

	public float LookAheadMaxDistanceIntra;

	public float LookAheadMinSecondsIntra;

	public float LookAheadTimeWorld;

	public float LookAheadRadiusFactorWorld;

	public float LookAheadMinDistanceWorld;

	public float LookAheadMaxDistanceWorld;

	public float LookAheadMinSecondsWorld;

	public RangeManager(PhysicsEnvironment environment)
	{
		Environment = environment;
		LookAheadTimeWorld = 1.0f;
		LookAheadRadiusFactorWorld = 5.0f;
		LookAheadMinDistanceWorld = 0.5f;
		LookAheadMaxDistanceWorld = 15.0f;
		LookAheadMinSecondsWorld = 0.1f;

		LookAheadTimeIntra = 0.5f;
		LookAheadRadiusFactorIntra = 0.9f;
		LookAheadMinDistanceIntra = 0.8f;
		LookAheadMaxDistanceIntra = 10.0f;
		LookAheadMinSecondsIntra = 0.1f;
	}

	public virtual void EnvironmentWillBeDeleted()
	{
	}

	public virtual void GetCollisionRangeBetweenObjects(RealObject firstObject, RealObject secondObject, ref float firstRange, ref float secondRange)
	{
		Core firstCore = firstObject.GetCore();
		Core secondCore = secondObject.GetCore();

		float firstSpeed = firstCore.CurrentSpeed + firstCore.MaxSurfaceRotationSpeed + NumericLimits.DoubleEpsilon;
		float secondSpeed = secondCore.CurrentSpeed + secondCore.MaxSurfaceRotationSpeed + NumericLimits.DoubleEpsilon;

		float sumSpeed = firstSpeed + secondSpeed;

		float minRadius;
		if (firstCore.UpperLimitRadius < secondCore.UpperLimitRadius)
		{
			minRadius = firstCore.UpperLimitRadius;
		}
		else
		{
			minRadius = secondCore.UpperLimitRadius;
		}
		float maxDistance = sumSpeed * LookAheadTimeIntra;

		if (minRadius * LookAheadRadiusFactorIntra < maxDistance)
		{
			maxDistance = minRadius * LookAheadRadiusFactorIntra;
		}
		if (maxDistance < LookAheadMinDistanceIntra)
		{
			maxDistance = LookAheadMinDistanceIntra;
		}

		if (maxDistance > LookAheadMaxDistanceIntra)
		{
			maxDistance = LookAheadMaxDistanceIntra;
		}

		maxDistance -= sumSpeed * Environment.GetDeltaPsiTime();

		if (maxDistance < LookAheadMinSecondsIntra * sumSpeed)
		{
			maxDistance = LookAheadMinSecondsIntra * sumSpeed;
		}

		firstSpeed += 0.2f * secondSpeed;
		secondSpeed += 0.18f * firstSpeed;

		float sum = firstSpeed + secondSpeed;
		float inverseSum = 1.0f / sum;

		firstRange = maxDistance * firstSpeed * inverseSum;
		secondRange = maxDistance * secondSpeed * inverseSum;
	}

	public virtual float GetCollisionRangeInWorld(RealObject realObject)
	{
		Core core = realObject.GetCore();

		float speed = core.CurrentSpeed + core.MaxSurfaceRotationSpeed + NumericLimits.DoubleEpsilon;

		float minRadius = core.UpperLimitRadius;

		float maxDistance = speed * LookAheadTimeWorld;

		if (minRadius * LookAheadRadiusFactorWorld < maxDistance)
		{
			maxDistance = minRadius * LookAheadRadiusFactorWorld;
		}
		if (maxDistance < LookAheadMinDistanceWorld)
		{
			maxDistance = LookAheadMinDistanceWorld;
		}

		if (maxDistance > LookAheadMaxDistanceWorld)
		{
			maxDistance = LookAheadMaxDistanceWorld;
		}

		maxDistance -= speed * Environment.GetDeltaPsiTime();

		if (maxDistance < core.UpperLimitRadius + LookAheadMinSecondsWorld * speed)
		{
			maxDistance = LookAheadMinSecondsWorld * speed + core.UpperLimitRadius;
		}

		return maxDistance;
	}
}
