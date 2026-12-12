using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.Collisions;

internal abstract class Solver3D
{
	public const float RootEpsilon = 3e-3f;

	public const int MaxStepsPerPsi = 20;
	public const int PsisPerSecond = ((int)(1.0f / TimeManager.MaxDeltaPsiTime));

	public abstract float GetValue(ref TransformMatrix firstWorldFromObject, ref TransformMatrix secondWorldFromObject);

	public float MaxDeviation;
	public float InverseMaxDeviation;

	public void SetMaxDeviation(float maxDeviation)
	{
		MaxDeviation = maxDeviation; InverseMaxDeviation = 1.0f / MaxDeviation;
	}

	protected PhysicsTime CalculateRoot(PhysicsTime startTime, PhysicsTime endTime, float value, float startValue, float endValue, RealObject firstObject, RealObject secondObject)
	{
		TransformMatrix firstWorldFromObject = default, secondWorldFromObject = default;

		int iterationCount = 0;
		while (true)
		{
			float valueDelta = endValue - startValue;
			PhysicsTime probeTime;

			probeTime = startTime;
			probeTime += (value - startValue) * (endTime - startTime) / valueDelta;

			if ((iterationCount & 0x3) == 3)
			{
				const int MaxIterations = 64;
				if (iterationCount > MaxIterations) return startTime;
				const float SecantWeight = 0.25f;
				const float MidpointWeight = 1.0f - SecantWeight;
				float startOffset = startTime - probeTime;
				float endOffset = endTime - probeTime;

				float twiceMidpointOffset = startOffset + endOffset;

				probeTime += twiceMidpointOffset * (MidpointWeight * 0.5f);
			}

			firstObject.CalculateAtMatrix(probeTime, ref firstWorldFromObject);
			secondObject.CalculateAtMatrix(probeTime, ref secondWorldFromObject);
			float probeValue = GetValue(ref firstWorldFromObject, ref secondWorldFromObject);

			if (MathF.Abs(probeValue - value) < RootEpsilon)
			{
				return probeTime;
			}
			iterationCount++;

			if (probeValue >= value)
			{
				startValue = probeValue;
				startTime = probeTime;
			}
			else
			{
				endValue = probeValue;
				endTime = probeTime;
			}
		}
	}

	public bool FindFirstTimeForValue(float value, PhysicsTime currentTime, PhysicsTime maxTime, int currentTimeCacheIndex,
		MatrixCache firstMatrixCache, MatrixCache secondMatrixCache, float? valueAtCurrentTime, ref PhysicsTime foundTime)
	{
		float startValue;

		if (valueAtCurrentTime is float knownValue)
		{
			startValue = knownValue;
		}
		else
		{
			ref TransformMatrix firstWorldFromObject = ref firstMatrixCache.GetMatrixAtNow();
			ref TransformMatrix secondWorldFromObject = ref secondMatrixCache.GetMatrixAtNow();
			startValue = GetValue(ref firstWorldFromObject, ref secondWorldFromObject);
		}

		if (startValue <= value)
		{
			foundTime = currentTime;
			return true;
		}

		PhysicsTime startTime = currentTime;
		int stepCacheIndex = currentTimeCacheIndex;

		while (true)
		{
			float timeStep = (startValue - value) * InverseMaxDeviation;
			if (startTime - maxTime + timeStep > 0.0f)
			{
				return false;
			}

			timeStep += timeStep;

			if (startTime - maxTime + timeStep > 0.0f)
			{
				timeStep = maxTime - startTime + NumericLimits.WorldResolution;
			}
			else if (timeStep < 0.0)
			{
				timeStep = 0.0f;
			}

			int rasterSteps = FloatConversion.FloatToInt(timeStep * (MaxStepsPerPsi * PsisPerSecond));

			if (rasterSteps < 1)
			{
				rasterSteps = 1;
			}
			stepCacheIndex += rasterSteps;

			float rasterizedTimeStep = rasterSteps * (1.0f / (MaxStepsPerPsi * PsisPerSecond));
			PhysicsTime endTime = startTime; endTime += rasterizedTimeStep;
			ref TransformMatrix firstWorldFromObject = ref firstMatrixCache.CalculateMatrixAt(endTime, stepCacheIndex);
			ref TransformMatrix secondWorldFromObject = ref secondMatrixCache.CalculateMatrixAt(endTime, stepCacheIndex);
			float endValue = GetValue(ref firstWorldFromObject, ref secondWorldFromObject);

			if (endValue <= value)
			{
				PhysicsTime rootTime = CalculateRoot(startTime, endTime, value, startValue, endValue, firstMatrixCache.Object, secondMatrixCache.Object);
				if (rootTime - maxTime > 0.0f)
				{
					return false;
				}
				foundTime = rootTime;
				return true;
			}
			if (stepCacheIndex == MaxStepsPerPsi) return false;
			startTime = endTime;
			startValue = endValue;
		}
	}

	public bool FindFirstTimeForCollisionValue(float value, float realSurfaceValue, PhysicsTime currentTime, PhysicsTime maxTime,
		MatrixCache firstMatrixCache, MatrixCache secondMatrixCache, float? valueAtCurrentTime, ref PhysicsTime foundTime)
	{
		float currentValue;
		{
			ref TransformMatrix firstWorldFromObject = ref firstMatrixCache.GetMatrixAtNow();
			ref TransformMatrix secondWorldFromObject = ref secondMatrixCache.GetMatrixAtNow();
			if (valueAtCurrentTime is not float knownValue)
			{
				currentValue = GetValue(ref firstWorldFromObject, ref secondWorldFromObject);
			}
			else
			{
				currentValue = knownValue;
			}
		}

		if (currentValue > value)
		{
			return FindFirstTimeForValue(value, currentTime, maxTime, currentTimeCacheIndex: 0, firstMatrixCache, secondMatrixCache, currentValue, ref foundTime);
		}

		float inverseMaxDeviation = 1.0f / MaxDeviation;

		float startValue = currentValue;
		PhysicsTime startTime = currentTime;
		int stepCacheIndex = 0;

		while (startTime - maxTime < 0.0f)
		{
			float timeStep = (startValue - realSurfaceValue) * inverseMaxDeviation;

			if (startTime - maxTime + timeStep > 0.0f)
			{
				timeStep = maxTime - startTime + NumericLimits.WorldResolution;
			}
			else if (timeStep < 0.0f)
			{
				timeStep = 0.0f;
			}

			int rasterSteps = FloatConversion.FloatToInt(timeStep * (MaxStepsPerPsi * PsisPerSecond));
			if (rasterSteps < 1) rasterSteps = 1;

			PhysicsTime endTime;
			float rasterizedTimeStep = rasterSteps * (1.0f / (MaxStepsPerPsi * PsisPerSecond));
			endTime = startTime + rasterizedTimeStep;
			stepCacheIndex += rasterSteps;
			ref TransformMatrix firstWorldFromObject = ref firstMatrixCache.CalculateMatrixAt(endTime, stepCacheIndex);
			ref TransformMatrix secondWorldFromObject = ref secondMatrixCache.CalculateMatrixAt(endTime, stepCacheIndex);

			float endValue = GetValue(ref firstWorldFromObject, ref secondWorldFromObject);

			if (endValue > value)
			{
				if (endTime - maxTime > 0.0f) return false;

				float valueAtEndTime = endValue;
				return FindFirstTimeForValue(value, endTime, maxTime, stepCacheIndex,
					firstMatrixCache, secondMatrixCache, valueAtEndTime, ref foundTime);
			}
			if (endValue <= currentValue)
			{
				foundTime = startTime;
				return true;
			}

			startTime = endTime;
			startValue = endValue;
		}

		return false;
	}
}
