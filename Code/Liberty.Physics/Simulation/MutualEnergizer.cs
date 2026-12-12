using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class MutualEnergizer
{
	private FloatPoint _translationDirectionWorldSpace;
	private FixedArray2<FloatPoint> _rotationDirectionsObjectSpace;
	private float _translationSpeedPotential;
	private FixedArray2<float> _translationInertia;
	private FixedArray2<float> _inverseTranslationInertia;
	private float _rotationSpeedPotential;
	private FixedArray2<float> _rotationInertia;
	private FixedArray2<float> _inverseRotationInertia;

	private float _rotationEnergyPotential;
	private float _translationEnergyPotential;

	public FixedArray2<Core> Cores;
	public float WholeMutualEnergy;

	private float CalculateImpulseToReduceEnergy(float speedPotential, float firstInverseMass, float secondInverseMass, float energyReduction)
	{
		energyReduction *= 2.0f;
		float divisor = 1.0f / (firstInverseMass + secondInverseMass);
		float root = (speedPotential * speedPotential - (firstInverseMass + secondInverseMass) * energyReduction);
		root = MathF.Abs(root);
		root = MathF.Sqrt(root);
		float impulse = (speedPotential - root) * divisor;
		return impulse;
	}

	public static float CalculateEnergyPotential(float speedPotential, float firstMass, float secondMass, float firstInverseMass, float secondInverseMass)
	{
		float impulse;

		float currentEnergy = secondMass * speedPotential * speedPotential;

		impulse = speedPotential / (firstInverseMass + secondInverseMass);

		float firstEnergy, secondEnergy;
		float speed;
		speed = speedPotential - impulse * secondInverseMass;
		secondEnergy = secondMass * speed * speed;

		speed = impulse * firstInverseMass;
		firstEnergy = firstMass * speed * speed;

		return 0.5f * (currentEnergy - firstEnergy - secondEnergy);
	}

	private static void GetRotationInertia(Core core, ref FloatPoint rotationDirectionObjectSpace, ref float rotationInertia, ref float inverseRotationInertia)
	{
		FloatPoint weightedDirection = default;
		weightedDirection.SetPairwiseProduct(in rotationDirectionObjectSpace, in core.GetRotationInertia());
		rotationInertia = weightedDirection.Length();
		if (rotationInertia < NumericLimits.DoubleEpsilon)
		{
			rotationInertia = 1.0f;
			inverseRotationInertia = 1.0f;
		}
		else
		{
			inverseRotationInertia = 1.0f / (rotationInertia);
		}
	}

	public void InitializeMutualEnergizer(Core firstCore, Core secondCore)
	{
		if (secondCore.PhysicallyUnmovable)
		{
			this.Cores[0] = secondCore;
			this.Cores[1] = firstCore;
		}
		else
		{
			this.Cores[1] = secondCore;
			this.Cores[0] = firstCore;
		}

		{
			_translationDirectionWorldSpace.Subtract(in Cores[1].Speed, in Cores[0].Speed);
			_translationSpeedPotential = _translationDirectionWorldSpace.GetLengthAndNormalize();
		}
		{
			FloatPoint firstRotationWorldSpace = default; Cores[0].WorldFromCoreLastPsi.TransformVector(in Cores[0].RotationSpeed, ref firstRotationWorldSpace);
			FloatPoint secondRotationWorldSpace = default; Cores[1].WorldFromCoreLastPsi.TransformVector(in Cores[1].RotationSpeed, ref secondRotationWorldSpace);
			FloatPoint rotationDifferenceWorldSpace = default; rotationDifferenceWorldSpace.Subtract(in secondRotationWorldSpace, in firstRotationWorldSpace);

			_rotationSpeedPotential = rotationDifferenceWorldSpace.GetLengthAndNormalize();
			Cores[0].WorldFromCoreLastPsi.InverseTransformVector(in rotationDifferenceWorldSpace, ref _rotationDirectionsObjectSpace[0]);
			rotationDifferenceWorldSpace.Multiply(-1.0f);
			Cores[1].WorldFromCoreLastPsi.InverseTransformVector(in rotationDifferenceWorldSpace, ref _rotationDirectionsObjectSpace[1]);

			GetRotationInertia(Cores[0], ref _rotationDirectionsObjectSpace[0], ref _rotationInertia[0], ref _inverseRotationInertia[0]);
			GetRotationInertia(Cores[1], ref _rotationDirectionsObjectSpace[1], ref _rotationInertia[1], ref _inverseRotationInertia[1]);
		}
		{
			_translationInertia[1] = Cores[1].GetMass();
			_inverseTranslationInertia[1] = Cores[1].GetInverseMass();
			if (Cores[0].PhysicallyUnmovable)
			{
				_translationInertia[0] = 10000 * _translationInertia[1];
				_inverseTranslationInertia[0] = _inverseTranslationInertia[1] * (1.0f / 10000.0f);
				_rotationInertia[0] = 10000 * _rotationInertia[1];
				_inverseRotationInertia[0] = _inverseRotationInertia[1] * (1.0f / 10000.0f);
			}
			else
			{
				_translationInertia[0] = Cores[0].GetMass();
				_inverseTranslationInertia[0] = Cores[0].GetInverseMass();
			}
		}
	}

	public void CalculateEnergyPotential()
	{
		_rotationEnergyPotential = CalculateEnergyPotential(_rotationSpeedPotential, _rotationInertia[0], _rotationInertia[1], _inverseRotationInertia[0], _inverseRotationInertia[1]);
		_translationEnergyPotential = CalculateEnergyPotential(_translationSpeedPotential, _translationInertia[0], _translationInertia[1], _inverseTranslationInertia[0], _inverseTranslationInertia[1]);
		WholeMutualEnergy = _translationEnergyPotential + _rotationEnergyPotential;
	}

	public void DestroyEnergyFraction(float fractionToDestroy)
	{
		float rotationImpulse = CalculateImpulseToReduceEnergy(_rotationSpeedPotential, _inverseRotationInertia[0], _inverseRotationInertia[1], fractionToDestroy * _rotationEnergyPotential);
		float translationImpulse = CalculateImpulseToReduceEnergy(_translationSpeedPotential, _inverseTranslationInertia[0], _inverseTranslationInertia[1], fractionToDestroy * _translationEnergyPotential);
		if (!Cores[0].PhysicallyUnmovable)
		{
			Cores[0].SpeedChange.AddMultiple(in _translationDirectionWorldSpace, _inverseTranslationInertia[0] * translationImpulse);
			Cores[0].RotationSpeedChange.AddMultiple(in _rotationDirectionsObjectSpace[0], _inverseRotationInertia[0] * rotationImpulse);
		}
		_translationDirectionWorldSpace.Multiply(-1.0f);
		Cores[1].SpeedChange.AddMultiple(in _translationDirectionWorldSpace, _inverseTranslationInertia[1] * translationImpulse);
		Cores[1].RotationSpeedChange.AddMultiple(in _rotationDirectionsObjectSpace[1], _inverseRotationInertia[1] * rotationImpulse);
	}
}
