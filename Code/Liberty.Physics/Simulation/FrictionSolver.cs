using System.Diagnostics;
using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class FrictionSolver
{
	public const float MaxAdhesionGauss = 0.01f;

	public const float DescendingSpeedup = 20.0f;

	private const float DiagonalRegularization = 1e-5f;

	private const int MaxConsecutiveNegativePushes = 9;

	public GreatMatrixManyZero DistanceChangeMatrix = new GreatMatrixManyZero();
	public float CorrectXFactor;
	public PhysicsEnvironment Environment;
	public SimulationEvent CurrentSimulationEvent;

	public ContactInfoList512 ContactInfos = new ContactInfoList512();

	public static float GetClosingSpeedOfCore(LongTermImpactSolver info,
		int coreIndex,
		in FloatPoint rotationSpeedCoreSpace, ref FloatPoint speedWorldSpace)
	{
		float result = speedWorldSpace.DotProduct(in info.SurfaceNormal) +
			rotationSpeedCoreSpace.DotProduct(in info.ContactCrossNormalCoreSpace[coreIndex]);
		return result;
	}

	public static float GetInverseVirtualMass(LongTermImpactSolver info) { return info.InverseVirtualMass; }

	public static void ApplyImpulse(LongTermImpactSolver info, float impulse)
	{
		Core? firstCore;
		if ((firstCore = info.ContactCores[0]) != null)
		{
			FloatPoint rotationResponse = default; rotationResponse.SetPairwiseProduct(in info.ContactCrossNormalCoreSpace[0], firstCore.GetInverseRotationInertia());
			firstCore.RotationSpeed.AddMultiple(in rotationResponse, -impulse);
			firstCore.Speed.AddMultiple(in info.SurfaceNormal, -impulse * firstCore.GetInverseMass());
		}

		Core? secondCore;
		if ((secondCore = info.ContactCores[1]) != null)
		{
			FloatPoint rotationResponse = default; rotationResponse.SetPairwiseProduct(in info.ContactCrossNormalCoreSpace[1], secondCore.GetInverseRotationInertia());
			secondCore.RotationSpeed.AddMultiple(in rotationResponse, impulse);
			secondCore.Speed.AddMultiple(in info.SurfaceNormal, impulse * secondCore.GetInverseMass());
		}
	}

	public static void AsyncApplyImpulse(LongTermImpactSolver info, float impulse)
	{
		Core? firstCore;
		if ((firstCore = info.ContactCores[0]) != null)
		{
			FloatPoint rotationResponse = default; rotationResponse.SetPairwiseProduct(in info.ContactCrossNormalCoreSpace[0], firstCore.GetInverseRotationInertia());
			firstCore.RotationSpeedChange.AddMultiple(in rotationResponse, -impulse);
			firstCore.SpeedChange.AddMultiple(in info.SurfaceNormal, -impulse * firstCore.GetInverseMass());
		}

		Core? secondCore;
		if ((secondCore = info.ContactCores[1]) != null)
		{
			FloatPoint rotationResponse = default; rotationResponse.SetPairwiseProduct(in info.ContactCrossNormalCoreSpace[1], secondCore.GetInverseRotationInertia());
			secondCore.RotationSpeedChange.AddMultiple(in rotationResponse, impulse);
			secondCore.SpeedChange.AddMultiple(in info.SurfaceNormal, impulse * secondCore.GetInverseMass());
		}
	}

	public static void TestPushCore(LongTermImpactSolver info, int coreIndex,
		ref FloatPoint rotationChange, ref FloatPoint speedChange, float factor)
	{
		Core? core = info.ContactCores[coreIndex];
		Debug.Assert(core != null);
		rotationChange.SetPairwiseProduct(in info.ContactCrossNormalCoreSpace[coreIndex], core.GetInverseRotationInertia());
		if (factor < 0.0f)
		{
			rotationChange.SetNegative(in rotationChange);
		}
		speedChange.SetMultiple(in info.SurfaceNormal, core.GetInverseMass() * factor);
	}

	public static float CalculateDesiredGapSpeed(float closingSpeed, float gapDifference, float speedupFactor)
	{
		float speedFactor = speedupFactor;
		if (gapDifference < 0.0f)
		{
			speedFactor *= DescendingSpeedup;
		}
		return gapDifference * speedFactor + closingSpeed;
	}

	public ResultCode TestGaussSolutionSuggestion(float[] pushResults, int[] activeContactIndices, int activeCount)
	{
		bool[] wasAlreadyTested = new bool[DistanceChangeMatrix.Columns];

		bool gaussFailed = false;
		{
			for (int activeIndex = 0; activeIndex < activeCount; activeIndex++)
			{
				int originalIndex = activeContactIndices[activeIndex];
				LongTermImpactSolver info = ContactInfos.ElementAt(originalIndex);

				float pushValue = pushResults[activeIndex];

				float allowedNegative = MaxAdhesionGauss * Environment._gravityLength;

				if (allowedNegative > pushValue * CorrectXFactor * GetInverseVirtualMass(info))
				{
					gaussFailed = true;
				}
				wasAlreadyTested[originalIndex] = true;
				DistanceChangeMatrix.ResultVector[originalIndex] = pushValue;
			}
		}
		{
			for (int contactIndex = 0; contactIndex < DistanceChangeMatrix.Columns; contactIndex++)
			{
				if (!wasAlreadyTested[contactIndex])
				{
					if (DistanceChangeMatrix.CheckInequalityRow(contactIndex) == ResultCode.Fault)
					{
						gaussFailed = true;
						return ResultCode.Fault;
					}
				}
			}
		}
		if (gaussFailed)
		{
			return ResultCode.Fault;
		}
		return ResultCode.Success;
	}

	public void ScaleResultVector()
	{
		int contactIndex;
		for (contactIndex = DistanceChangeMatrix.Columns - 1; contactIndex >= 0; contactIndex--)
		{
			DistanceChangeMatrix.ResultVector[contactIndex] *= CorrectXFactor;
		}
	}

	public void NormalizeConstraintEquation()
	{
		float maxValue = 0.0f;
		int row;
		for (row = DistanceChangeMatrix.Columns - 1; row >= 0; row--)
		{
			float testValue = DistanceChangeMatrix.MatrixValues[row * DistanceChangeMatrix.AlignedRowLength + row];
			if (testValue > maxValue)
			{
				maxValue = testValue;
			}
		}

		float matrixScale;
		if (maxValue > NumericLimits.DoubleEpsilon)
		{
			matrixScale = 1.0f / maxValue;
		}
		else
		{
			matrixScale = 1.0f;
		}

		CorrectXFactor = matrixScale;

		maxValue = 0.0f;
		for (row = DistanceChangeMatrix.Columns - 1; row >= 0; row--)
		{
			float testValue = MathF.Abs(DistanceChangeMatrix.DesiredVector[row]);
			if (testValue > maxValue)
			{
				maxValue = testValue;
			}
		}

		float desiredScale;
		if (maxValue > NumericLimits.DoubleEpsilon)
		{
			desiredScale = 1.0f / maxValue;
		}
		else
		{
			desiredScale = 1.0f;
			maxValue = 1.0f;
		}

		CorrectXFactor *= maxValue;

		for (row = 0; row < DistanceChangeMatrix.Columns; row++)
		{
			int rowStart = row * DistanceChangeMatrix.AlignedRowLength;
			for (int column = 0; column < DistanceChangeMatrix.AlignedRowLength; column++)
			{
				DistanceChangeMatrix.MatrixValues[rowStart + column] *= matrixScale;
			}
		}

		for (row = DistanceChangeMatrix.Columns - 1; row >= 0; row--)
		{
			DistanceChangeMatrix.DesiredVector[row] *= desiredScale;
		}
	}

	public void SolveLinearEquationAndPush(FrictionSystem frictionSystem, int[] activeContactIndices, int activeCount)
	{
		int supposedActiveCount;
		GreatMatrixManyZero activesMatrix = new GreatMatrixManyZero();
		activesMatrix.Columns = activeCount;
		activesMatrix.CalculateAlignedRowLength();

		this.NormalizeConstraintEquation();
		activesMatrix.DesiredVector = new float[activesMatrix.AlignedRowLength];
		activesMatrix.ResultVector = new float[activesMatrix.AlignedRowLength];
		activesMatrix.MatrixValues = new float[activeCount * activesMatrix.AlignedRowLength];

		Array.Clear(DistanceChangeMatrix.ResultVector, 0, DistanceChangeMatrix.AlignedRowLength);

		activesMatrix.FillFromBiggerMatrix(DistanceChangeMatrix, activeContactIndices, activeCount);

		LinearConstraintSolver constraintSolver = new LinearConstraintSolver();

		for (int diagonalIndex = 0; diagonalIndex < DistanceChangeMatrix.Columns; diagonalIndex++)
		{
			DistanceChangeMatrix.MatrixValues[diagonalIndex * DistanceChangeMatrix.AlignedRowLength + diagonalIndex] += DiagonalRegularization;
		}

		bool solved = false;
		if (activesMatrix.Solve() == ResultCode.Success)
		{
			if ((TestGaussSolutionSuggestion(activesMatrix.ResultVector, activeContactIndices, activeCount) == ResultCode.Success))
			{
				solved = true;
			}
		}

		if (!solved)
		{
			supposedActiveCount = frictionSystem.GetSupposedActiveContactCount();
			if (constraintSolver.InitializeAndSolve(DistanceChangeMatrix.MatrixValues, DistanceChangeMatrix.DesiredVector, DistanceChangeMatrix.ResultVector, DistanceChangeMatrix.Columns, supposedActiveCount) == ResultCode.Success)
			{
				solved = true;
			}
		}
		if (solved)
		{
			this.ScaleResultVector();
			float energyBefore = frictionSystem.GetKineticEnergyOfSystem();
			this.DoResultingPushes(frictionSystem);
			float energyAfter = frictionSystem.GetKineticEnergyOfSystem();
			float maxEnergyGain = frictionSystem.GetMaxEnergyGain();
			if (energyAfter <= energyBefore + maxEnergyGain)
			{
				frictionSystem.ConfirmComplexPushes();
			}
			else
			{
				frictionSystem.UndoComplexPushes();
			}
		}
	}

	public void DoResultingPushes(FrictionSystem frictionSystem)
	{
		int contactIndex = 0;
		for (ContactPoint? contactPoint = frictionSystem.GetFirstContactPoint();
			contactPoint != null;
			contactIndex++, contactPoint = frictionSystem.GetNextContactPoint(contactPoint))
		{
			float impulseNow;

			if ((contactIndex < frictionSystem._complexNotNecessaryCount) || false)
			{
				impulseNow = 0.0f;
			}
			else
			{
				impulseNow = DistanceChangeMatrix.ResultVector[contactIndex];

				bool inactive = false;
				if (impulseNow > 0.0f)
				{
					if (contactPoint._hasNegativePullSince >= 0)
					{
						contactPoint._hasNegativePullSince = -1;
					}
					else
					{
						contactPoint._hasNegativePullSince--;
					}
				}
				else
				{
					if (impulseNow == 0.0f)
					{
						contactPoint._hasNegativePullSince = 0;
						impulseNow = contactPoint._nowFrictionPressure * 0.0f * this.CurrentSimulationEvent.DeltaTime;
						inactive = true;
					}
					else
					{
						if (contactPoint._hasNegativePullSince < 0)
						{
							contactPoint._hasNegativePullSince = 0;
						}
						contactPoint._hasNegativePullSince++;
						if (contactPoint._hasNegativePullSince > MaxConsecutiveNegativePushes)
						{
							contactPoint._hasNegativePullSince = 0;
						}
					}
				}
				if (!inactive)
				{
					LongTermImpactSolver info = contactPoint.GetContactInfo();
					AsyncApplyImpulse(info, impulseNow);
				}

				if (impulseNow < 0.0f)
				{
					impulseNow = 0.0f;
				}
			}

			contactPoint._nowFrictionPressure = impulseNow * this.CurrentSimulationEvent.InverseDeltaTime;
		}
	}

	public void SetupContactInfos(FrictionSystem frictionSystem)
	{
		int nextMatrixIndex = 0;
		int skippedCounter = 0;
		for (ContactPoint? contactPoint = frictionSystem.GetFirstContactPoint();
			contactPoint != null;
			contactPoint = frictionSystem.GetNextContactPoint(contactPoint))
		{
			LongTermImpactSolver info = contactPoint.GetContactInfo();

			if (skippedCounter < frictionSystem._complexNotNecessaryCount)
			{
				info.IndexInFrictionSystem = -1;
				continue;
			}
			skippedCounter++;

			info.Friction.FrictionInfos[0] = contactPoint.GetSynapse(0).GetObject().GetCore().RequireFrictionInfo(frictionSystem);
			info.Friction.FrictionInfos[1] = contactPoint.GetSynapse(1).GetObject().GetCore().RequireFrictionInfo(frictionSystem);
			info.Friction.GapLength = contactPoint.GetGapLength();
			info.Friction.HasNegativePullSince = contactPoint._hasNegativePullSince;

			ContactInfos.Add(info);
			info.IndexInFrictionSystem = (short)nextMatrixIndex++;
		}
	}

	public void CalculateDistanceMatrixColumn(int currentContactPointIndex,
		Core core, FrictionInfoForCore frictionInfo,
		ref FloatPoint rotationChange, ref FloatPoint translationChange)
	{
		for (int springIndex = 0; springIndex < frictionInfo.FrictionSprings.ElementCount; springIndex++)
		{
			ContactPoint contactPoint = frictionInfo.FrictionSprings.ElementAt(springIndex);
			int row = contactPoint.GetContactInfo().IndexInFrictionSystem;
			if (row < 0) continue;

			int sideIndex = 1;
			float factor;

			LongTermImpactSolver info = ContactInfos.ElementAt(row);

			if (info.ContactCores[0] == core)
			{
				sideIndex = 0;
				factor = -1.0f;
			}
			else
			{
				factor = +1.0f;
				sideIndex = 1;
			}
			if (info.ContactCores[sideIndex] != null)
			{
				float speedChange = factor * GetClosingSpeedOfCore(info, sideIndex, in rotationChange, ref translationChange);
				DistanceChangeMatrix.MatrixValues[row * DistanceChangeMatrix.AlignedRowLength + currentContactPointIndex] += speedChange;
			}
		}
	}

	public int CalculateSolverPsi(FrictionSystem frictionSystem, int[] activeContactIndices)
	{
		{
			int matrixSize = (DistanceChangeMatrix.AlignedRowLength * DistanceChangeMatrix.Columns);
			for (int valueIndex = matrixSize - 1; valueIndex >= 0; valueIndex--)
			{
				DistanceChangeMatrix.MatrixValues[valueIndex] = 0.0f;
			}
		}

		int activeCount = 0;
		for (int contactIndex = 0; contactIndex < ContactInfos.Count(); contactIndex++)
		{
			LongTermImpactSolver info = ContactInfos.ElementAt(contactIndex);
			float closingSpeed = info.GetClosingSpeed();

			float gapDifference = MinDistanceSettings.Instance.FrictionDistance - info.Friction.GapLength;
			DistanceChangeMatrix.DesiredVector[contactIndex] = CalculateDesiredGapSpeed(closingSpeed, gapDifference, 1.0f);

			{
				if (info.Friction.HasNegativePullSince != 0)
				{
					activeContactIndices[activeCount] = contactIndex;
					activeCount++;
				}
			}

			Core? firstCore = info.ContactCores[0];
			if (firstCore != null)
			{
				FloatPoint rotationChange = default, translationChange = default;
				TestPushCore(info, 0, ref rotationChange, ref translationChange, -1.0f);
				CalculateDistanceMatrixColumn(contactIndex, firstCore, info.Friction.FrictionInfos[0], ref rotationChange, ref translationChange);
			}

			Core? secondCore = info.ContactCores[1];
			if (secondCore != null)
			{
				FloatPoint rotationChange = default, translationChange = default;
				TestPushCore(info, 1, ref rotationChange, ref translationChange, +1.0f);
				CalculateDistanceMatrixColumn(contactIndex, secondCore, info.Friction.FrictionInfos[1], ref rotationChange, ref translationChange);
			}
		}
		int listIndex = 0;
		for (ContactPoint? contactPoint = frictionSystem.GetFirstContactPoint();
			contactPoint != null;
			listIndex++, contactPoint = frictionSystem.GetNextContactPoint(contactPoint))
		{
			if (contactPoint.GetContactInfo().IndexInFrictionSystem < 0) continue;
			if (contactPoint.GetContactInfo().IndexInFrictionSystem != listIndex)
			{
				throw PhysicsLog.FatalError();
			}
		}

		return activeCount;
	}

	public static void EaseTwoContactPoints(ContactPoint firstContact, ContactPoint secondContact,
		ref FloatPoint firstEaseDifference, ref FloatPoint secondEaseDifference,
		float easeFactor)
	{
		Core referenceCore = firstContact.GetSynapse(0).OwnerObject.PhysicalCore;

		float reverseFactor;
		if (referenceCore != secondContact.GetSynapse(0).OwnerObject.PhysicalCore)
		{
			reverseFactor = -1.0f;
		}
		else
		{
			reverseFactor = 1.0f;
		}

		LongTermImpactSolver firstInfo = firstContact.GetContactInfo();
		LongTermImpactSolver secondInfo = secondContact.GetContactInfo();

		FloatPoint firstSpringWorldSpace = default, secondSpringWorldSpace = default;
		firstSpringWorldSpace.SetMultiple(in firstInfo.FrictionSpanVectors[0], firstContact._frictionSpanCoordinates[0]);
		firstSpringWorldSpace.AddMultiple(in firstInfo.FrictionSpanVectors[1], firstContact._frictionSpanCoordinates[1]);

		secondSpringWorldSpace.SetMultiple(in secondInfo.FrictionSpanVectors[0], secondContact._frictionSpanCoordinates[0]);
		secondSpringWorldSpace.AddMultiple(in secondInfo.FrictionSpanVectors[1], secondContact._frictionSpanCoordinates[1]);

		ref FloatPoint firstContactPointWorldSpace = ref firstInfo.ContactPointWorldSpace;
		ref FloatPoint secondContactPointWorldSpace = ref secondInfo.ContactPointWorldSpace;

		FloatPoint connectionDirection = default;
		connectionDirection.Subtract(in firstContactPointWorldSpace, in secondContactPointWorldSpace);

		connectionDirection.Normalize();

		FloatPoint firstEasePart = default, secondEasePart = default;
		float firstPartLength = connectionDirection.DotProduct(in firstSpringWorldSpace);
		float secondPartLength = connectionDirection.DotProduct(in secondSpringWorldSpace);

		firstEasePart.SetMultiple(in connectionDirection, firstPartLength);
		secondEasePart.SetMultiple(in connectionDirection, secondPartLength * reverseFactor);

		FloatPoint optimalPart = default;
		optimalPart.Add(in firstEasePart, in secondEasePart);
		optimalPart.Multiply(0.5f);

		FloatPoint firstDifference = default, secondDifference = default;
		firstDifference.SubtractAndMultiply(in optimalPart, in firstEasePart, easeFactor);
		secondDifference.SubtractAndMultiply(in optimalPart, in secondEasePart, easeFactor * reverseFactor);

		firstEaseDifference.Add(in firstDifference);
		secondEaseDifference.Add(in secondDifference);
	}

	public static void EaseFrictionPair(FrictionCorePair pair)
	{
		int contactCount = pair.GetContactPointCount();
		ContactPoint[] contactPoints = new ContactPoint[contactCount];

		float easingFactor = 1.0f / ((float)contactCount + NumericLimits.DoubleEpsilon);

		FloatPoint[] easeDifferences = new FloatPoint[contactCount];

		int firstIndex = 0;
		for (firstIndex = pair._contactPoints.Count() - 1; firstIndex >= 0; firstIndex--)
		{
			ContactPoint contactPoint = pair._contactPoints.ElementAt(firstIndex);
			contactPoints[firstIndex] = contactPoint;
			easeDifferences[firstIndex].SetToZero();
		}

		for (firstIndex = 0; firstIndex < contactCount - 1; firstIndex++)
		{
			ContactPoint firstContact = contactPoints[firstIndex];
			if ((firstContact._nowFrictionPressure > NumericLimits.DoubleEpsilon) || true)
			{
				for (int secondIndex = firstIndex + 1; secondIndex < contactCount; secondIndex++)
				{
					ContactPoint secondContact = contactPoints[secondIndex];
					if ((secondContact._nowFrictionPressure > NumericLimits.DoubleEpsilon) || true)
					{
						float normalDeviation = firstContact.GetContactInfo().SurfaceNormal.DotProduct(in secondContact.GetContactInfo().SurfaceNormal);

						normalDeviation = MathF.Abs(normalDeviation) - 1.0f;
						normalDeviation = MathF.Abs(normalDeviation);
						if ((normalDeviation < 1E-3f) || false)
						{
							EaseTwoContactPoints(secondContact, firstContact, ref easeDifferences[secondIndex], ref easeDifferences[firstIndex], easingFactor);
						}
					}
				}
			}
		}

		if (true)
		{
			for (firstIndex = 0; firstIndex < contactCount; firstIndex++)
			{
				ContactPoint contactPoint = contactPoints[firstIndex];
				if ((contactPoint._nowFrictionPressure > NumericLimits.DoubleEpsilon) || true)
				{
					contactPoint.EaseTheFrictionForce(ref easeDifferences[firstIndex]);
				}
			}
		}
	}

	public FrictionSolver(FrictionSystem frictionSystem, SimulationEvent simulationEvent)
	{
		Environment = frictionSystem._environment;
		CurrentSimulationEvent = simulationEvent;

		DistanceChangeMatrix.Columns = frictionSystem._contactPointCount - frictionSystem._complexNotNecessaryCount;
		DistanceChangeMatrix.CalculateAlignedRowLength();

		DistanceChangeMatrix.MatrixValues = new float[DistanceChangeMatrix.AlignedRowLength * DistanceChangeMatrix.Columns];
		DistanceChangeMatrix.DesiredVector = new float[DistanceChangeMatrix.AlignedRowLength];
		DistanceChangeMatrix.ResultVector = new float[DistanceChangeMatrix.AlignedRowLength];
	}
}
