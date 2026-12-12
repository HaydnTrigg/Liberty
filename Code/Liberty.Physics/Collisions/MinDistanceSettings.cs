using System;

namespace Liberty.Physics.Collisions;

internal class MinDistanceSettings
{
	public const int MaxMinimizeStepsBeforeLoopCheck = 20;
	public const int MaxPiercings = 2;
	public const int MaxStepsForCollisionDistanceDecrease = 64;

	public static MinDistanceSettings Instance = new MinDistanceSettings();

	public float RealCollisionDistance;
	public float MinCollisionDistance;
	public float[] CollisionDistances = new float[MaxStepsForCollisionDistanceDecrease];

	public float MinimumFrictionDistance;
	public float FrictionDistance;
	public float KeeperDistance;
	public float SpeedAfterKeeperDistance;
	public float DistanceKeepersSafety;
	public float MaxDistanceForFriction;
	public float MaxDistanceForImpactSystem;

	public float MinDistanceChangeForceDistance;
	public float MinVerticalSpeedAtCollision;

	public int MaxSpawnedMinDistanceCount;

	public float EventQueueMinDeltaTimeBase;

	public void SetCollisionTolerance(float tolerance)
	{
		RealCollisionDistance = 0.1f * tolerance;

		MinCollisionDistance = RealCollisionDistance + 0.9f * tolerance;
		MinimumFrictionDistance = MinCollisionDistance + 0.0f * tolerance;

		for (int stepIndex = MaxStepsForCollisionDistanceDecrease - 1; stepIndex >= 0; stepIndex--)
		{
			CollisionDistances[stepIndex] = MinCollisionDistance + (stepIndex / (float)(MaxStepsForCollisionDistanceDecrease)) * (MinimumFrictionDistance - MinCollisionDistance);
		}
		FrictionDistance = MinimumFrictionDistance + 1.0f * tolerance;

		KeeperDistance = FrictionDistance + 0.3f * tolerance;

		SpeedAfterKeeperDistance = MathF.Sqrt(2.0f * (KeeperDistance - MinCollisionDistance) * 9.81f);
		DistanceKeepersSafety = 0.01f * tolerance;
		MaxDistanceForFriction = FrictionDistance + 2.5f * tolerance;
		MaxDistanceForImpactSystem = FrictionDistance + 20.0f * tolerance;

		MinVerticalSpeedAtCollision = 2.0f * tolerance;

		MinDistanceChangeForceDistance = MinCollisionDistance * 0.1f;
	}

	public void SetEventQueueMinDeltaTimeBase(float timeBase)
	{
		EventQueueMinDeltaTimeBase = timeBase;
	}

	public MinDistanceSettings()
	{
		SetCollisionTolerance(0.01f);
		SetEventQueueMinDeltaTimeBase(1.0f);
		MaxSpawnedMinDistanceCount = 1000;
	}
}
