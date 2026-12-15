using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class CoreReactionSolver
{
	public FixedArray2<FloatPoint> DirectionWorldSpace;
	public FixedArray3<FloatPoint> FirstCrossDirectionPositionCoreSpace;
	public FixedArray3<FloatPoint> SecondCrossDirectionPositionCoreSpace;
	public FixedArray3<FloatPoint> FirstCrossTimesInverseInertia;
	public FixedArray3<FloatPoint> SecondCrossTimesInverseInertia;

	public TransformMatrix VelocityFromImpulseDirectionSpace;
	public FloatPoint DeltaVelocityDirectionSpace;

	private void InitializeCoreTranslation(in FloatPoint positionWorld, Core core,
		Span<FloatPoint> crossDirectionPositionCore,
		Span<FloatPoint> crossTimesInverseMass, float sign)
	{
		ref readonly TransformMatrix worldFromCore = ref core.GetWorldFromCorePsi();

		FloatPoint positionRelativeToCore = default;
		positionRelativeToCore.Subtract(in positionWorld, in core.GetPositionPsi());

		ref readonly FloatPoint inverseMasses = ref core.GetInverseMasses();

		{
			FloatPoint crossProductWorld = default;
			crossProductWorld.CalculateCrossProduct(in positionRelativeToCore, in DirectionWorldSpace[0]);

			worldFromCore.InverseTransformVector(in crossProductWorld, ref crossDirectionPositionCore[0]);
			crossDirectionPositionCore[0].HesseValue = 1.0f;

			crossTimesInverseMass[0].SetLineWiseMultiply4(in crossDirectionPositionCore[0], in inverseMasses);

			float matrixEntry = VelocityFromImpulseDirectionSpace.GetElement(0, 0) + crossTimesInverseMass[0].DotProduct4(in crossDirectionPositionCore[0]);
			VelocityFromImpulseDirectionSpace.SetElement(0, 0, matrixEntry);

			float directionVelocity = core.RotationSpeed.DotProduct(in crossDirectionPositionCore[0]) + core.Speed.DotProduct(in DirectionWorldSpace[0]);
			DeltaVelocityDirectionSpace.Coordinates[0] += directionVelocity * sign;
		}

		{
			FloatPoint crossProductWorld = default;
			crossProductWorld.CalculateCrossProduct(in positionRelativeToCore, in DirectionWorldSpace[1]);

			worldFromCore.InverseTransformVector(in crossProductWorld, ref crossDirectionPositionCore[1]);
			crossDirectionPositionCore[1].HesseValue = 1.0f;

			crossTimesInverseMass[1].SetLineWiseMultiply4(in crossDirectionPositionCore[1], in inverseMasses);

			float matrixEntry = VelocityFromImpulseDirectionSpace.GetElement(1, 1) + crossTimesInverseMass[1].DotProduct4(in crossDirectionPositionCore[1]);
			VelocityFromImpulseDirectionSpace.SetElement(1, 1, matrixEntry);

			matrixEntry = VelocityFromImpulseDirectionSpace.GetElement(0, 1) + crossTimesInverseMass[1].DotProduct(in crossDirectionPositionCore[0]);
			VelocityFromImpulseDirectionSpace.SetElement(0, 1, matrixEntry);

			float directionVelocity = core.RotationSpeed.DotProduct(in crossDirectionPositionCore[1]) + core.Speed.DotProduct(in DirectionWorldSpace[1]);
			DeltaVelocityDirectionSpace.Coordinates[1] += directionVelocity * sign;
		}
	}

	public void InitializeTranslationWorldSpace(Core? firstCore, Core? secondCore, in FloatPoint positionWorld,
		in FloatPoint firstDirectionWorld,
		in FloatPoint secondDirectionWorld)
	{
		DirectionWorldSpace[0] = firstDirectionWorld;
		DirectionWorldSpace[1] = secondDirectionWorld;

		VelocityFromImpulseDirectionSpace = default;
		DeltaVelocityDirectionSpace.SetToZero();

		if (firstCore != null)
		{
			InitializeCoreTranslation(in positionWorld, firstCore, FirstCrossDirectionPositionCoreSpace, FirstCrossTimesInverseInertia, 1.0f);
		}

		if (secondCore != null)
		{
			InitializeCoreTranslation(in positionWorld, secondCore, SecondCrossDirectionPositionCoreSpace, SecondCrossTimesInverseInertia, -1.0f);
		}
	}

	public void ExertTwoDimensionalImpulse(Core? firstCore, Core? secondCore, ref FloatPoint directionSpaceImpulse)
	{
		if (firstCore != null)
		{
			float inverseMass = firstCore.GetInverseMass();
			firstCore.Speed.AddMultiple(in DirectionWorldSpace[0], directionSpaceImpulse.Coordinates[0] * inverseMass);
			firstCore.Speed.AddMultiple(in DirectionWorldSpace[1], directionSpaceImpulse.Coordinates[1] * inverseMass);
			firstCore.RotationSpeed.AddMultiple(in FirstCrossTimesInverseInertia[0], directionSpaceImpulse.Coordinates[0]);
			firstCore.RotationSpeed.AddMultiple(in FirstCrossTimesInverseInertia[1], directionSpaceImpulse.Coordinates[1]);
		}

		if (secondCore != null)
		{
			float inverseMass = secondCore.GetInverseMass();
			secondCore.Speed.AddMultiple(in DirectionWorldSpace[0], -directionSpaceImpulse.Coordinates[0] * inverseMass);
			secondCore.Speed.AddMultiple(in DirectionWorldSpace[1], -directionSpaceImpulse.Coordinates[1] * inverseMass);
			secondCore.RotationSpeed.AddMultiple(in SecondCrossTimesInverseInertia[0], -directionSpaceImpulse.Coordinates[0]);
			secondCore.RotationSpeed.AddMultiple(in SecondCrossTimesInverseInertia[1], -directionSpaceImpulse.Coordinates[1]);
		}
	}
}
