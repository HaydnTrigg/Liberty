using Liberty.Physics.Controllers;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class FrictionCorePair
{
	public const float MaxEnergyDestroyFraction = 0.1f;

	internal VectorList<ContactPoint> _contactPoints = new VectorList<ContactPoint>();

	public int NextEasePsiNumber;
	public PhysicsTime LastImpactTime;
	public float IntegratedAntiEnergy;
	public FixedArray2<Core> Cores;

	public float GetSumSlideWay(SimulationEvent simulationEvent)
	{
		float sum = 0.0f;
		for (int contactIndex = _contactPoints.Count() - 1; contactIndex >= 0; contactIndex--)
		{
			ContactPoint contactPoint = _contactPoints.ElementAt(contactIndex);
			sum += contactPoint.GetPossibleFrictionSlideWay();
		}
		return sum * simulationEvent.DeltaTime * simulationEvent.DeltaTime;
	}

	public void CalculateFrictionForces(SimulationEvent simulationEvent)
	{
		float maxLocalSpringLength = GetSumSlideWay(simulationEvent);

		float sumDeltaEnergy = 0.0f;

		for (int contactIndex = _contactPoints.Count() - 1; contactIndex >= 0; contactIndex--)
		{
			ContactPoint contactPoint = _contactPoints.ElementAt(contactIndex);
			contactPoint.ClipPretension(maxLocalSpringLength);

			sumDeltaEnergy += contactPoint.ApplyFrictionLocalConstraint2d(simulationEvent);
		}

		if ((sumDeltaEnergy > 0.0f))
		{
			IntegratedAntiEnergy += sumDeltaEnergy;
		}
	}

	public int GetContactPointCount()
	{
		return _contactPoints.Count();
	}

	public void AddContactPoint(ContactPoint contactPoint)
	{
		_contactPoints.Add(contactPoint);
	}

	public void RemoveContactPoint(ContactPoint contactPoint)
	{
		_contactPoints.Remove(contactPoint);
	}

	public int CheckAllContactPointsValid(FrictionSystem frictionSystem)
	{
		int totalNumberRemaining = _contactPoints.Count();
		for (int contactIndex = _contactPoints.Count() - 1; contactIndex >= 0; contactIndex--)
		{
			ContactPoint contactPoint = _contactPoints.ElementAt(contactIndex);
			contactPoint.RecalculateFrictionValues();
			LongTermImpactSolver info = contactPoint.GetContactInfo();
			contactPoint.ReadMaterialsForContactSituation(info);

			if (info.FrictionIsBroken)
			{
				totalNumberRemaining--;
				frictionSystem.DeleteContactPoint(contactPoint);
			}
		}

		return totalNumberRemaining;
	}

	public void RemoveEnergyGainedByRealFriction()
	{
		IntegratedAntiEnergy *= Cores[0].Environment.GetIntegratedEnergyDamp();
		if (IntegratedAntiEnergy < 0.0f)
		{
			return;
		}

		float destroyedEnergy;
		destroyedEnergy = DestroyMutualEnergy(IntegratedAntiEnergy);
		IntegratedAntiEnergy -= destroyedEnergy;
	}

	private float DestroyMutualEnergy(float energyToDestroy)
	{
		MutualEnergizer mutualEnergizer = new MutualEnergizer();
		mutualEnergizer.InitializeMutualEnergizer(Cores[0], Cores[1]);

		mutualEnergizer.CalculateEnergyPotential();
		float maxEnergyToDestroy = MaxEnergyDestroyFraction * mutualEnergizer.WholeMutualEnergy;
		if (energyToDestroy > maxEnergyToDestroy)
		{
			energyToDestroy = maxEnergyToDestroy;
		}
		if (mutualEnergizer.WholeMutualEnergy < NumericLimits.DoubleEpsilon)
		{
			return 0.0f;
		}
		float fractionToDestroy = energyToDestroy / mutualEnergizer.WholeMutualEnergy;

		mutualEnergizer.DestroyEnergyFraction(fractionToDestroy);
		return energyToDestroy;
	}

	public FrictionCorePair()
	{
		LastImpactTime = -1000.0f;
		IntegratedAntiEnergy = 0.0f;
		NextEasePsiNumber = 1;
	}
}
