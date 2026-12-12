using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal ref struct ImpactSolver
{
	internal float _rescueSpeed;
	internal FixedArray2<float> _virtualMass;
	internal bool _delayingIsAllowed;
	internal ref TransformMatrix _firstWorldFromCore;
	internal ref TransformMatrix _secondWorldFromCore;
	internal FixedArray2<FloatPoint> _rotationSpeed;
	internal FixedArray2<FloatPoint> _translationSpeed;
	internal FixedArray2<FloatPoint> _rotationSpeedChange;
	internal FixedArray2<FloatPoint> _translationSpeedChange;
	internal FloatPoint _relativeWorldSpeed;
	internal FloatPoint _worldPushDirection;
	internal FloatPoint _integralPushesWorld;

	internal ref TransformMatrix WorldFromCore(int coreIndex) { if (coreIndex == 0) return ref _firstWorldFromCore; return ref _secondWorldFromCore; }

	public FixedArray2<Core> Cores;
	public ref FloatPoint FirstObjectPoint;
	public ref FloatPoint SecondObjectPoint;
	public float PercentEnergyConservation;
	public float CosFriction;
	public float SinFriction;
	public ref FloatPoint SurfaceNormal;
	public ref FloatPoint Speed;

	public ref FloatPoint ObjectPoint(int coreIndex) { if (coreIndex == 0) return ref FirstObjectPoint; return ref SecondObjectPoint; }

	public const float SafetyFactorForDelay = 1.2f;
	public const float SystemImpactSpeedAddon = 0.01f;
	public const float InverseHalfConservationSteps = 0.5f;
	public const float ImpactEpsilon = 10E-5f;
	public const int MaxPushCount = 100;

	private void GetRelativeSpeedVector()
	{
		FloatPoint firstSurfaceSpeed = default, secondSurfaceSpeed = default;
		Cores[0].GetSurfaceSpeedOnTest(in FirstObjectPoint, in _translationSpeed[0], in _rotationSpeed[0], ref firstSurfaceSpeed);
		Cores[1].GetSurfaceSpeedOnTest(in SecondObjectPoint, in _translationSpeed[1], in _rotationSpeed[1], ref secondSurfaceSpeed);
		_relativeWorldSpeed.Subtract(in secondSurfaceSpeed, in firstSurfaceSpeed);
	}

	private void GetWorldPushDirection()
	{
		FloatPoint surfaceComponent = default;

		_worldPushDirection.Set(in _relativeWorldSpeed);
		_worldPushDirection.Normalize();

		float cosAngle = _worldPushDirection.DotProduct(in SurfaceNormal);

		if ((cosAngle > 0.0f))
		{
			_worldPushDirection.Set(in _integralPushesWorld);
			_worldPushDirection.Normalize();
			return;
		}

		if ((cosAngle > -CosFriction))
		{
			float negatedCosAngle = -cosAngle;
			surfaceComponent.AddMultiple(in _worldPushDirection, in SurfaceNormal, negatedCosAngle);
			surfaceComponent.Normalize();
			surfaceComponent.Multiply(SinFriction);

			_worldPushDirection.AddMultiple(in surfaceComponent, in SurfaceNormal, -CosFriction);
		}
	}

	private void ConfirmImpact(int coreIndex)
	{
		Core core = Cores[coreIndex];
		core.Speed.Set(in _translationSpeed[coreIndex]);
		core.RotationSpeed.Set(in _rotationSpeed[coreIndex]);
		AnomalyLimits anomalyLimits = core.Environment.GetAnomalyLimits();

		if (core.ImpactsSinceLastPsi > anomalyLimits.GetMaxCollisionsPerPsi())
		{
			AnomalyManager anomalyManager = core.Environment.GetAnomalyManager();
			core.TemporarilyUnmovable = anomalyManager.MaxCollisionsExceededCheckFreezing();
		}
	}

	private void UndoPush()
	{
		if (!Cores[0].PhysicallyUnmovable)
		{
			_rotationSpeed[0].Subtract(in _rotationSpeedChange[0]);
			_translationSpeed[0].Subtract(in _translationSpeedChange[0]);
		}
		if (!Cores[1].PhysicallyUnmovable)
		{
			_rotationSpeed[1].Subtract(in _rotationSpeedChange[1]);
			_translationSpeed[1].Subtract(in _translationSpeedChange[1]);
		}
	}

	private void DoRescuePush(scoped ref FloatPoint normalizedPushDirection, bool panicMode)
	{
		FloatPoint firstWorldPoint = default, secondWorldPoint = default;
		WorldFromCore(0).TransformPoint(in ObjectPoint(0), ref firstWorldPoint);
		WorldFromCore(1).TransformPoint(in ObjectPoint(1), ref secondWorldPoint);

		FloatPoint separationDirection = default;

		separationDirection.SetMultiple(in normalizedPushDirection, -1.0f);

		FloatPoint translation = default, rotation = default, firstSurfaceSpeed = default, secondSurfaceSpeed = default;

		rotation.Set(in _rotationSpeed[0]);
		translation.Set(in _translationSpeed[0]);
		Cores[0].GetSurfaceSpeedOnTest(in FirstObjectPoint, in translation, in rotation, ref firstSurfaceSpeed);

		rotation.Set(in _rotationSpeed[1]);
		translation.Set(in _translationSpeed[1]);
		Cores[1].GetSurfaceSpeedOnTest(in SecondObjectPoint, in translation, in rotation, ref secondSurfaceSpeed);

		FloatPoint relativeSpeedWorld = default;
		relativeSpeedWorld.Subtract(in secondSurfaceSpeed, in firstSurfaceSpeed);

		float distanceVelocity = relativeSpeedWorld.DotProduct(in separationDirection);
		if (panicMode)
		{
			if (distanceVelocity > 0.0f)
			{
				distanceVelocity = 0.0f;
			}
		}

		float desiredVelocityChange =
			_rescueSpeed - distanceVelocity;

		if (desiredVelocityChange < 0.0f)
		{
			return;
		}

		FloatPoint pushDirectionCore = default;
		FloatPoint pushDirectionWorld = default;
		FloatPoint testRotationSpeed = default;
		FloatPoint testTranslationSpeed = default;
		FloatPoint testSurfaceSpeed = default;
		float distanceSpeedPerImpulse = 0.0f;

		pushDirectionWorld.Set(in separationDirection);

		if (!Cores[1].PhysicallyUnmovable)
		{
			ref TransformMatrix worldFromCore = ref WorldFromCore(1);
			worldFromCore.InverseTransformVector(in pushDirectionWorld, ref pushDirectionCore);

			Cores[1].TestPushCore(in SecondObjectPoint, in pushDirectionCore, in pushDirectionWorld, ref testTranslationSpeed, ref testRotationSpeed);
			Cores[1].GetSurfaceSpeedOnTest(in SecondObjectPoint, in testTranslationSpeed, in testRotationSpeed, ref testSurfaceSpeed);
			distanceSpeedPerImpulse += pushDirectionWorld.DotProduct(in testSurfaceSpeed);
		}

		if (!Cores[0].PhysicallyUnmovable)
		{
			ref TransformMatrix worldFromCore = ref WorldFromCore(0);
			pushDirectionWorld.Multiply(-1.0f);
			worldFromCore.InverseTransformVector(in pushDirectionWorld, ref pushDirectionCore);

			Cores[0].TestPushCore(in FirstObjectPoint, in pushDirectionCore, in pushDirectionWorld, ref testTranslationSpeed, ref testRotationSpeed);
			Cores[0].GetSurfaceSpeedOnTest(in FirstObjectPoint, in testTranslationSpeed, in testRotationSpeed, ref testSurfaceSpeed);
			distanceSpeedPerImpulse += pushDirectionWorld.DotProduct(in testSurfaceSpeed);
		}

		float resultingPush = desiredVelocityChange / (distanceSpeedPerImpulse + 1e-15f);
		if (resultingPush < 0.0f)
		{
			return;
		}

		FloatPoint impulseCore = default, impulseWorld = default;

		if (!Cores[0].PhysicallyUnmovable)
		{
			ref TransformMatrix worldFromCore = ref WorldFromCore(0);
			impulseWorld.SetMultiple(in separationDirection, -resultingPush);
			worldFromCore.InverseTransformVector(in impulseWorld, ref impulseCore);
			Cores[0].TestPushCore(in FirstObjectPoint, in impulseCore, in impulseWorld, ref _translationSpeedChange[0], ref _rotationSpeedChange[0]);
			_rotationSpeed[0].Add(in _rotationSpeedChange[0]);
			_translationSpeed[0].Add(in _translationSpeedChange[0]);
		}

		if (!Cores[1].PhysicallyUnmovable)
		{
			ref TransformMatrix worldFromCore = ref WorldFromCore(1);
			impulseWorld.SetMultiple(in separationDirection, resultingPush);
			worldFromCore.InverseTransformVector(in impulseWorld, ref impulseCore);
			Cores[1].TestPushCore(in SecondObjectPoint, in impulseCore, in impulseWorld, ref _translationSpeedChange[1], ref _rotationSpeedChange[1]);
			_rotationSpeed[1].Add(in _rotationSpeedChange[1]);
			_translationSpeed[1].Add(in _translationSpeedChange[1]);
		}
	}

	public void DoImpact(Span<Core> pushedCores, bool allowDelaying, int systemPushCount, float rescueSpeedAddon)
	{
		float virtualSpeed, giveBackSpeed = 0.0f;
		float usedConservation;

		usedConservation = 1.0f - (1.0f / (systemPushCount * InverseHalfConservationSteps + 1.0f))
			* (1.0f - PercentEnergyConservation);

		_rescueSpeed = (float)(MinDistanceSettings.Instance.MinVerticalSpeedAtCollision + rescueSpeedAddon) * SafetyFactorForDelay;

		_delayingIsAllowed = allowDelaying;
		pushedCores[0] = Cores[0];
		pushedCores[1] = Cores[1];

		_firstWorldFromCore = ref Cores[0].WorldFromCoreLastPsi;
		_secondWorldFromCore = ref Cores[1].WorldFromCoreLastPsi;

		float firstMass, secondMass;
		firstMass = Cores[0].GetMass();
		secondMass = Cores[1].GetMass();
		if (Cores[0].PhysicallyUnmovable)
		{
			firstMass = secondMass * 10000000.0f;
		}

		if (Cores[1].PhysicallyUnmovable)
		{
			secondMass = firstMass * 10000000.0f;
		}

		_rotationSpeed[0].Add(in Cores[0].RotationSpeed, in Cores[0].RotationSpeedChange);
		_translationSpeed[0].Add(in Cores[0].Speed, in Cores[0].SpeedChange);
		_rotationSpeed[1].Add(in Cores[1].RotationSpeed, in Cores[1].RotationSpeedChange);
		_translationSpeed[1].Add(in Cores[1].Speed, in Cores[1].SpeedChange);

		this.GetRelativeSpeedVector();
		Speed.Set(in _relativeWorldSpeed);

		int pushCount = 0;

		float impulse = this.EstimatePushImpulse() * 0.1f;

		float normalSpeed = _relativeWorldSpeed.DotProduct(in SurfaceNormal);

		if (normalSpeed > -ImpactEpsilon)
		{
			FloatPoint pushDirection = default; pushDirection.SetNegative(in SurfaceNormal);
			DoRescuePush(ref pushDirection, true);

			if (systemPushCount > 10)
			{
				_delayingIsAllowed = false;
			}
		}
		else
		{
			this.GetWorldPushDirection();

			_integralPushesWorld.SetToZero();
			virtualSpeed = -SurfaceNormal.DotProduct(in _relativeWorldSpeed);

			giveBackSpeed = virtualSpeed * MathF.Sqrt(usedConservation);
			giveBackSpeed += SystemImpactSpeedAddon * MathF.Sqrt((float)systemPushCount);

			while ((virtualSpeed > 0.0f) && (pushCount < MaxPushCount))
			{
				pushCount++;
				DoPush(impulse);
				GetRelativeSpeedVector();
				virtualSpeed = -SurfaceNormal.DotProduct(in _relativeWorldSpeed);
				GetWorldPushDirection();
			}

			giveBackSpeed += virtualSpeed;
			_worldPushDirection.SetMultiple(in SurfaceNormal, -1.0f);
			if ((giveBackSpeed > 0.0f) && (pushCount != MaxPushCount))
			{
				DoPush(1);
				GetRelativeSpeedVector();
				float testNormalSpeed = SurfaceNormal.DotProduct(in _relativeWorldSpeed);
				float normalSpeedChange = testNormalSpeed + virtualSpeed;
				float targetPush;
				if (MathF.Abs(normalSpeedChange) > ImpactEpsilon)
				{
					targetPush = giveBackSpeed / (normalSpeedChange);
				}
				else
				{
					targetPush = 0.0f;
				}
				UndoPush();
				DoPush(targetPush);
			}

			DoRescuePush(ref _worldPushDirection, false);
		}

		Cores[0].ClipVelocity(ref _translationSpeed[0], ref _rotationSpeed[0]);
		Cores[1].ClipVelocity(ref _translationSpeed[1], ref _rotationSpeed[1]);

		DelayDecision(pushedCores);

		if (Cores[0].TemporarilyUnmovable | Cores[1].TemporarilyUnmovable)
		{
			{
				Core core = Cores[0];
				core.TemporarilyUnmovable = !core.PhysicallyUnmovable;
				core.SpeedChange.Add(in core.Speed);
				core.RotationSpeedChange.Add(in core.RotationSpeed);
				core.Speed.SetToZero();
				core.RotationSpeed.SetToZero();
				pushedCores[0] = core;
			}
			{
				Core core = Cores[1];
				core.TemporarilyUnmovable = !core.PhysicallyUnmovable;
				core.SpeedChange.Add(in core.Speed);
				core.RotationSpeedChange.Add(in core.RotationSpeed);
				core.Speed.SetToZero();
				core.RotationSpeed.SetToZero();
				pushedCores[1] = core;
			}
		}

		return;
	}

	private void DelayDecision(Span<Core> pushedCores)
	{
		Cores[0].ImpactsSinceLastPsi = (short)(Cores[0].ImpactsSinceLastPsi + (Cores[0].PhysicallyUnmovable ? 0 : 1));
		Cores[1].ImpactsSinceLastPsi = (short)(Cores[1].ImpactsSinceLastPsi + (Cores[1].PhysicallyUnmovable ? 0 : 1));

		if (_delayingIsAllowed)
		{
			int delayedCoreIndex;
			int otherCoreIndex;

			if (_virtualMass[0] > _virtualMass[1])
			{
				delayedCoreIndex = 0;
				otherCoreIndex = 1;
			}
			else
			{
				delayedCoreIndex = 1;
				otherCoreIndex = 0;
			}

			if (!pushedCores[delayedCoreIndex].PhysicallyUnmovable)
			{
				FloatPoint delayerTranslationSpeed = default, delayerRotationSpeed = default;
				FloatPoint otherTranslationSpeed = default, otherRotationSpeed = default;

				otherRotationSpeed.Set(in _rotationSpeed[otherCoreIndex]);
				otherTranslationSpeed.Set(in _translationSpeed[otherCoreIndex]);
				delayerRotationSpeed.Set(in Cores[delayedCoreIndex].RotationSpeed);
				delayerTranslationSpeed.Set(in Cores[delayedCoreIndex].Speed);

				float closingSpeed;
				{
					FloatPoint relativeWorldSpeed = default;
					Core.GetSurfaceSpeedDifferenceOnTest(Cores[delayedCoreIndex], Cores[otherCoreIndex],
						in ObjectPoint(delayedCoreIndex), in ObjectPoint(otherCoreIndex),
						in delayerTranslationSpeed, in delayerRotationSpeed,
						in otherTranslationSpeed, in otherRotationSpeed,
						ref relativeWorldSpeed);
					closingSpeed = relativeWorldSpeed.DotProduct(in SurfaceNormal);
					if (delayedCoreIndex != 0)
					{
						closingSpeed *= -1.0f;
					}
				}

				if (closingSpeed < -_rescueSpeed * 1.0f / SafetyFactorForDelay)
				{
					pushedCores[delayedCoreIndex] = null;
					ClearCoreChangeValues();
					ConfirmImpact(1 - delayedCoreIndex);
					DelayOfImpact(delayedCoreIndex);
					Cores[delayedCoreIndex].ImpactsSinceLastPsi--;
					return;
				}
			}
		}
		ClearCoreChangeValues();
		ConfirmImpact(0);
		ConfirmImpact(1);
	}

	private void DelayOfImpact(int delayedCoreIndex)
	{
		Core core = Cores[delayedCoreIndex];
		core.SpeedChange.Subtract(in _translationSpeed[delayedCoreIndex], in core.Speed);
		core.RotationSpeedChange.Subtract(in _rotationSpeed[delayedCoreIndex], in core.RotationSpeed);
	}

	private void ClearCoreChangeValues()
	{
		Cores[0].RotationSpeedChange.SetToZero();
		Cores[0].SpeedChange.SetToZero();
		Cores[1].RotationSpeedChange.SetToZero();
		Cores[1].SpeedChange.SetToZero();
	}

	private void DoPush(float impulse)
	{
		FloatPoint impulseCore = default;
		FloatPoint impulseWorld = default;

		impulseWorld.Set(in _worldPushDirection);

		impulseWorld.Multiply(impulse);

		if (!Cores[0].PhysicallyUnmovable)
		{
			_firstWorldFromCore.InverseTransformVector(in impulseWorld, ref impulseCore);
			Cores[0].TestPushCore(in FirstObjectPoint, in impulseCore, in impulseWorld, ref _translationSpeedChange[0], ref _rotationSpeedChange[0]);
			_rotationSpeed[0].Add(in _rotationSpeedChange[0]);
			_translationSpeed[0].Add(in _translationSpeedChange[0]);
		}

		if (!Cores[1].PhysicallyUnmovable)
		{
			impulseWorld.Multiply(-1.0f);
			_secondWorldFromCore.InverseTransformVector(in impulseWorld, ref impulseCore);
			Cores[1].TestPushCore(in SecondObjectPoint, in impulseCore, in impulseWorld, ref _translationSpeedChange[1], ref _rotationSpeedChange[1]);
			_rotationSpeed[1].Add(in _rotationSpeedChange[1]);
			_translationSpeed[1].Add(in _translationSpeedChange[1]);
		}
	}

	private void CalculateVirtualMasses(in FloatPoint worldDirectionNormal)
	{
		int coreIndex;
		FloatPoint directionWorld = default;
		directionWorld.Set(in worldDirectionNormal);
		for (coreIndex = 1; coreIndex >= 0; coreIndex--)
		{
			FloatPoint directionCore = default;
			WorldFromCore(coreIndex).InverseTransformVector(in directionWorld, ref directionCore);
			_virtualMass[coreIndex] = Cores[coreIndex].CalculateCorrectVirtualMass(in ObjectPoint(coreIndex), in directionCore, in directionWorld);
			directionWorld.Multiply(-1.0f);
		}

		if (Cores[0].PhysicallyUnmovable)
		{
			_virtualMass[0] = _virtualMass[1] * 100000.0f;
		}
		if (Cores[1].PhysicallyUnmovable)
		{
			_virtualMass[1] = _virtualMass[0] * 100000.0f;
		}
	}

	private float EstimatePushImpulse()
	{
		CalculateVirtualMasses(in SurfaceNormal);

		float firstNormalSpeed, secondNormalSpeed;
		firstNormalSpeed = 0.0f;

		secondNormalSpeed = -_relativeWorldSpeed.DotProduct(in SurfaceNormal);

		float firstSpeedAfterPush;
		float inverseMassSum = 1.0f / (_virtualMass[0] + _virtualMass[1]);

		firstSpeedAfterPush = (2.0f * _virtualMass[1] * secondNormalSpeed + firstNormalSpeed * (_virtualMass[0] - _virtualMass[1]));
		firstSpeedAfterPush *= inverseMassSum;

		float firstSpeedChange = firstSpeedAfterPush - firstNormalSpeed;

		return (firstSpeedChange * _virtualMass[0]);
	}

	internal void GetCosSinForImpact(float frictionFactor, float percentEnergyConservation, scoped ref float cosFriction, scoped ref float sinFriction)
	{
		float impactFrictionFactor = frictionFactor * (1.0f + MathF.Sqrt(percentEnergyConservation));
		float frictionAngle = MathF.Atan(impactFrictionFactor);
		float frictionCosine = FloatMath.ApproximateCos(frictionAngle);
		cosFriction = frictionCosine;
		sinFriction = frictionCosine * impactFrictionFactor;
	}
}
